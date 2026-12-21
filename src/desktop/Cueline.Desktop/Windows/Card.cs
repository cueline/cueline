namespace Cueline.Desktop;

/// <summary>
/// A plain window of one colour, on top of everything, over the part of the screen being recorded —
/// the clapperboard, as a desktop has to hold it up.
/// <para>
/// A browser draws the card inside the page. A desktop application cannot be asked to, so the card
/// is a window of its own: borderless, never activated, transparent to the mouse, and above every
/// other window including the application's. ffmpeg records the screen, not the application, so it
/// sees the card like anything else.
/// </para>
/// <para>
/// Its own thread and its own message loop, because a window belongs to the thread that made it and
/// a test thread has no loop to pump.
/// </para>
/// </summary>
internal sealed class Card : IDisposable
{
    private const string ClassName = "CuelineCard";

    // Kept in a static field because the window outlives every call that could hold it: a delegate
    // the garbage collector frees while Windows still calls it is a crash with no stack.
    private static readonly Native.WindowProcedure Procedure = Handle;

    private static readonly object Registering = new();

    private static readonly HashSet<string> Registered = [];

    private readonly Thread _thread;

    private IntPtr _window;

    private Card(int x, int y, int width, int height, (byte R, byte G, byte B) colour, bool onTop = true)
    {
        using var shown = new ManualResetEventSlim();

        _thread = new Thread(() => Run(x, y, width, height, colour, onTop, shown)) { IsBackground = true, Name = "Cueline card" };
        _thread.Start();

        if (!shown.Wait(TimeSpan.FromSeconds(5)))
            throw new CuelineException("The clapperboard window did not appear within five seconds.");
    }

    /// <summary>Puts the card up over this rectangle of the screen, in physical pixels.</summary>
    public static Card Show(int x, int y, int width, int height, (byte R, byte G, byte B) colour)
        => new(x, y, width, height, colour);

    /// <summary>
    /// Puts a plain window over this rectangle, directly behind <paramref name="application"/>.
    /// <para>
    /// ffmpeg films the screen, not the application, so whatever lies behind the application is one
    /// closing window away from the film: a start window giving way to a main window once showed
    /// a second of someone's mail. With this behind the application the gap shows one flat colour, and
    /// the windows the application opens later still come up in front of it.
    /// </para>
    /// </summary>
    public static Card Behind(IntPtr application, int x, int y, int width, int height, (byte R, byte G, byte B) colour)
    {
        var card = new Card(x, y, width, height, colour, onTop: false);
        Native.SetWindowPos(card._window, application, 0, 0, 0, 0, Native.OrderOnly);

        return card;
    }

    /// <summary>The card's window, for telling it apart from everybody else's.</summary>
    public IntPtr Window => _window;

    /// <summary>Takes the card down and waits until its window is gone.</summary>
    public void Dispose()
    {
        if (_window != IntPtr.Zero)
            Native.PostMessage(_window, Native.WmClose, IntPtr.Zero, IntPtr.Zero);

        _thread.Join(TimeSpan.FromSeconds(5));
    }

    private void Run(int x, int y, int width, int height, (byte R, byte G, byte B) colour, bool onTop, ManualResetEventSlim shown)
    {
        var instance = Native.GetModuleHandle(null);
        var name = Register(instance, colour);

        _window = Native.CreateWindowEx(
            (onTop ? Native.WsExTopmost : 0) | Native.WsExToolWindow | Native.WsExNoActivate | Native.WsExTransparent,
            name,
            null,
            Native.WsPopup | Native.WsVisible,
            x,
            y,
            width,
            height,
            IntPtr.Zero,
            IntPtr.Zero,
            instance,
            IntPtr.Zero);

        shown.Set();

        if (_window == IntPtr.Zero)
            return;

        while (Native.GetMessage(out var message, IntPtr.Zero, 0, 0) > 0)
        {
            Native.TranslateMessage(ref message);
            Native.DispatchMessage(ref message);
        }
    }

    /// <summary>
    /// One window class per colour, registered once per process. The colour is the class's own
    /// background, so the window paints itself with nothing to draw.
    /// </summary>
    private static string Register(IntPtr instance, (byte R, byte G, byte B) colour)
    {
        var name = $"{ClassName}{colour.R:X2}{colour.G:X2}{colour.B:X2}";

        lock (Registering)
        {
            if (Registered.Contains(name))
                return name;

            var windowClass = new Native.WindowClass
            {
                Size = (uint)System.Runtime.InteropServices.Marshal.SizeOf<Native.WindowClass>(),
                Procedure = System.Runtime.InteropServices.Marshal.GetFunctionPointerForDelegate(Procedure),
                Instance = instance,
                Background = Native.CreateSolidBrush((uint)(colour.R | (colour.G << 8) | (colour.B << 16))),
                ClassName = name,
            };

            Native.RegisterClassEx(ref windowClass);
            Registered.Add(name);
        }

        return name;
    }

    private static IntPtr Handle(IntPtr window, uint message, IntPtr wParam, IntPtr lParam)
    {
        switch (message)
        {
            case Native.WmClose:
                Native.DestroyWindow(window);
                return IntPtr.Zero;

            case Native.WmDestroy:
                Native.PostQuitMessage(0);
                return IntPtr.Zero;

            default:
                return Native.DefWindowProc(window, message, wParam, lParam);
        }
    }
}
