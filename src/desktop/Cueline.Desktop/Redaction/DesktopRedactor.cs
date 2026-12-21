using System.Runtime.InteropServices;
using System.Windows.Automation;

namespace Cueline.Desktop;

/// <summary>
/// Covers data on a desktop before ffmpeg records it: a solid block over each control a story or
/// <c>look.redact.automationIds</c> names, and over each fixed rectangle. See <see cref="Redaction"/>.
/// <para>
/// Built the way <see cref="DesktopLook"/> draws the light, because a desktop application cannot be
/// asked to draw a cover: one layered window over the recorded picture, above everything, never
/// activated and transparent to the mouse, painted per pixel — opaque where a cover is, clear
/// everywhere else. ffmpeg records the screen, so the film shows the cover and never what was under
/// it. The window belongs to the story's own process, so the frame guard lets it be.
/// </para>
/// <para>
/// Every <see cref="PollMs"/> the controls are found again and the blocks moved onto them; a control
/// that cannot be found has no block until it can. Always a solid block: a blur would need the pixels
/// underneath, which is the one thing a cover exists not to read — <c>"style": "blur"</c> is covered
/// as a block on a desktop.
/// </para>
/// </summary>
internal sealed partial class DesktopRedactor : IDisposable
{
    /// <summary>How often the covered controls are found again and their blocks moved.</summary>
    internal const int PollMs = 50;

    private const string ClassName = "CuelineRedact";
    private const int Pad = 2;

    private readonly Func<AutomationElement> _window;
    private readonly Func<(int X, int Y)> _origin;
    private readonly int _width;
    private readonly int _height;
    private readonly int _colour;
    private readonly List<Redaction> _asked = [];
    private readonly HashSet<int> _seen = [];
    private readonly object _gate = new();
    private readonly CancellationTokenSource _stopping = new();

    private readonly object _placing = new();
    private readonly ManualResetEventSlim _started = new();

    private (int X, int Y, int Width, int Height)[] _blocks = [];
    private (int X, int Y) _at;
    private int _version;
    private volatile int _painted = -1;
    private volatile bool _failed;
    private Thread? _painter;
    private Task? _poll;

    /// <summary>Covers in the given colour, over a picture of this size at the stage's origin.</summary>
    public DesktopRedactor(Func<AutomationElement> window, Func<(int X, int Y)> origin, int width, int height, RedactLook? look)
    {
        _window = window;
        _origin = origin;
        _width = width;
        _height = height;
        _colour = Argb((look ?? RedactLook.Default).Color);
    }

    /// <summary>
    /// How many of the things asked to be covered were found and covered at least once, or <c>null</c>
    /// when nothing was asked to be.
    /// </summary>
    public int? Places
    {
        get
        {
            lock (_gate)
                return _asked.Count == 0 ? null : _seen.Count;
        }
    }

    /// <summary>Covers more, from now to the end of the story.</summary>
    public Task AddAsync(IReadOnlyList<Redaction> redactions, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(redactions);
        cancellationToken.ThrowIfCancellationRequested();

        foreach (var redaction in redactions)
        {
            if (redaction.Kind is not (RedactionKind.AutomationId or RedactionKind.Area or RedactionKind.Element))
                throw new CuelineException(
                    $"A desktop story cannot cover a {redaction.Kind}: selectors and text patterns belong to a " +
                    "browser page. Use Redaction.AutomationId, Redaction.Rectangle or .Redact(() => element).");
        }

        lock (_gate)
            _asked.AddRange(redactions);

        if (_painter is null)
        {
            _painter = new Thread(Paint) { IsBackground = true, Name = "Cueline redaction" };
            _painter.Start();

            // A cover window that could not be made covers nothing; said now, not after the film.
            if (!_started.Wait(TimeSpan.FromSeconds(5), cancellationToken) || _failed)
                throw new CuelineException("The window that covers redacted controls could not be made.");

            // The poll outlives this call: it ends with the redactor (_stopping), not with this call's token.
            _poll = Task.Run(PollAsync, CancellationToken.None);
        }

        return RefreshAsync(cancellationToken);
    }

    /// <summary>
    /// Finds every covered control now, moves its block onto it and waits until the window shows it —
    /// before a take starts and before a picture is taken. A story whose redaction finds something
    /// other than a control is told here.
    /// </summary>
    public async Task RefreshAsync(CancellationToken cancellationToken = default)
    {
        var wanted = Place(quiet: false);
        var waited = System.Diagnostics.Stopwatch.StartNew();

        while (_painted < wanted && !_failed && waited.ElapsedMilliseconds < 1000)
            await Task.Delay(5, cancellationToken);
    }

    /// <summary>Takes the cover window down.</summary>
    public void Dispose()
    {
        if (_stopping.IsCancellationRequested)
            return;

        _stopping.Cancel();

        try
        {
            _poll?.Wait(TimeSpan.FromSeconds(2));
        }
        catch (AggregateException)
        {
            // Stopped; there is nothing left to cover.
        }

        _painter?.Join(TimeSpan.FromSeconds(5));
        _started.Dispose();

        // A poll still finishing its pass only reads IsCancellationRequested, which a disposed source still answers.
        _stopping.Dispose();
    }

    /// <summary>
    /// Where a block goes in the picture, in its own pixels from the top-left corner, or <c>null</c> when
    /// what it covers is not there now. Internal so the arithmetic can be checked without a window.
    /// </summary>
    /// <param name="found">The control's bounds on the screen, in physical pixels.</param>
    /// <param name="origin">Where the picture's top-left corner is on the screen.</param>
    /// <param name="area">A fixed rectangle in the picture, which wins over <paramref name="found"/>.</param>
    internal static (int X, int Y, int Width, int Height)? Bounds(System.Windows.Rect? found, (int X, int Y) origin, RedactArea? area)
    {
        if (area is { } a)
            return (a.X, a.Y, a.Width, a.Height);

        if (found is not { } r || r.IsEmpty || r.Width <= 0 || r.Height <= 0)
            return null;

        // A little larger than the control, so its edge does not show round the block.
        return (
            (int)Math.Floor(r.X) - origin.X - Pad,
            (int)Math.Floor(r.Y) - origin.Y - Pad,
            (int)Math.Ceiling(r.Width) + (2 * Pad),
            (int)Math.Ceiling(r.Height) + (2 * Pad));
    }

    private async Task PollAsync()
    {
        while (!_stopping.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(PollMs, _stopping.Token);
            }
            catch (OperationCanceledException)
            {
                return;
            }

            try
            {
                Place(quiet: true);
            }
            catch (Exception)
            {
                // One pass that failed is tried again at the next; the covers must keep following.
            }
        }
    }

    /// <summary>
    /// Finds everything covered and hands the blocks to the window, one pass at a time so an older,
    /// slower pass never overwrites a newer one. Returns the version the window has to show.
    /// </summary>
    private int Place(bool quiet)
    {
        lock (_placing)
        {
            Redaction[] now;

            lock (_gate)
                now = [.. _asked];

            var corner = _origin();
            var placed = new List<(int, int, int, int)>();
            var found = new List<int>();

            for (var i = 0; i < now.Length; i++)
            {
                try
                {
                    if (Bounds(Find(now[i]), corner, now[i].Area) is { } bounds)
                    {
                        placed.Add(bounds);
                        found.Add(i);
                    }
                }
                catch (Exception e) when (e is ElementNotAvailableException or InvalidOperationException or COMException
                    || (quiet && e is not OutOfMemoryException))
                {
                    // The window is between takes, or the control went away: no block until it is back.
                }
            }

            lock (_gate)
            {
                _blocks = [.. placed];
                _at = corner;
                _version++;

                // Counted as covered only when the window that draws the block exists.
                if (!_failed)
                    _seen.UnionWith(found);

                return _version;
            }
        }
    }

    private System.Windows.Rect? Find(Redaction what)
    {
        switch (what.Kind)
        {
            case RedactionKind.Area:
                return null;

            case RedactionKind.AutomationId:
                return _window().FindFirst(
                    TreeScope.Descendants,
                    new PropertyCondition(AutomationElement.AutomationIdProperty, what.Value))?.Current.BoundingRectangle;

            default:
                return what.Find!() is AutomationElement element
                    ? element.Current.BoundingRectangle
                    : throw new CuelineException("A redaction in a desktop story has to find an AutomationElement.");
        }
    }

    private static readonly IntPtr TopMost = new(-1);
}
