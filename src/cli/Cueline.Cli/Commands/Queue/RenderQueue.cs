using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

using Cueline.Artifacts;
using Cueline.Render;

namespace Cueline.Cli.Commands;

/// <summary>
/// <c>cueline render &lt;assembly&gt; &lt;slug&gt; &lt;slug&gt;…</c> and <c>cueline render &lt;assembly&gt; --all</c>
/// (and both without an assembly, for stories played through <c>"test.command"</c>): many films, one
/// after another, each with its own result.
/// <para>
/// The order is the order of the arguments; with <c>--all</c>, by line, then by place in the line
/// (Order, the films with none last), then by slug — see <see cref="Order"/>. Everything is checked
/// once, before the first film: the slugs (a misspelt one stops the queue before anything is said) and
/// what <c>doctor</c> would say is missing. A film that fails does not stop the queue unless
/// <c>--stop-on-error</c> asks; <c>--timeout &lt;minutes&gt;</c> limits each film — its test run is
/// ended with everything it started — and a <c>STOP</c> file in the cache, looked for between films,
/// ends the queue cleanly after the film being made. The file is removed when it is honoured, and one
/// left from before the queue started is removed at the start, so a STOP stops one queue, never the next.
/// </para>
/// <para>
/// At the end, every film with its outcome, how long it took and why — in the console, in
/// <c>.cueline/cache/queue.json</c>, and for each film made or failed in its working folder
/// (<c>last-render.json</c>), which <c>cueline describe</c> reads as <c>"lastRender"</c>. The exit code is
/// 1 when any film failed.
/// </para>
/// <para>
/// With <c>--isolated</c>, the films are recorded in one Windows Sandbox, set up once: each film's
/// narration is said first, then the Sandbox records them in turn, then each recorded film is cut
/// here. Cutting waits for the Sandbox to finish: ffmpeg on this machine would take the processor
/// from the recording running beside it, and a recording short of processor drops frames.
/// </para>
/// </summary>
internal static partial class RenderQueue
{
    /// <summary>The file in the cache that stops a queue after the film being made.</summary>
    public const string StopFileName = "STOP";

    /// <summary>The last queue's summary, in the cache.</summary>
    public const string SummaryFileName = "queue.json";

    /// <summary>A film's last render, in its working folder.</summary>
    public const string LastRenderFileName = "last-render.json";

    /// <summary>The options of <c>render</c> that take a value.</summary>
    internal static readonly string[] Valued = ["--lang", "--export", "--formats", "--variant", "--timeout", "--story"];

    private static readonly JsonSerializerOptions Writing = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    /// <summary>
    /// Whether a <c>render</c> command line asks for a queue: <c>--all</c>, more than one story, or
    /// one of the options only a queue has (<c>--timeout</c>, <c>--stop-on-error</c>).
    /// </summary>
    /// <param name="rest">The arguments after <c>render</c>.</param>
    public static bool Asked(string[] rest)
    {
        ArgumentNullException.ThrowIfNull(rest);

        var (_, slugs) = Split(rest);

        return rest.Contains("--all") || slugs.Count > 1 || rest.Contains("--timeout") || rest.Contains("--stop-on-error");
    }

    /// <summary>
    /// The assembly — the first argument when it names one — and the stories, from the arguments after
    /// <c>render</c>: every one that is neither an option nor an option's value, and <c>--story</c>'s.
    /// </summary>
    internal static (string? Assembly, IReadOnlyList<string> Slugs) Split(string[] rest)
    {
        var positional = new List<string>();

        for (var i = 0; i < rest.Length; i++)
        {
            if (rest[i] == "--story" && i + 1 < rest.Length)
                positional.Add(rest[++i]);
            else if (Valued.Contains(rest[i]))
                i++;
            else if (!rest[i].StartsWith('-'))
                positional.Add(rest[i]);
        }

        return positional.Count > 0 && Arguments.IsAssembly(positional[0])
            ? (positional[0], positional[1..])
            : (null, positional);
    }

    /// <summary>Runs <c>cueline render … </c> as a queue, from its arguments.</summary>
    public static async Task<int> RunAsync(string[] rest)
    {
        ArgumentNullException.ThrowIfNull(rest);

        var (assembly, slugs) = Split(rest);
        var all = rest.Contains("--all");

        if (all && slugs.Count > 0)
            throw new CuelineException($"'cueline render --all' renders every story; leave out the stories named ({string.Join(", ", slugs)}), or leave out --all.");

        if (!all && slugs.Count == 0)
            throw new CuelineException("'cueline render' needs the stories to render, or --all for every one.");

        var options = new QueueOptions(
            RenderOptions.Parse(rest),
            StopOnError: rest.Contains("--stop-on-error"),
            Timeout(Arguments.Option(rest, "--timeout")),
            RenewIndex: rest.Contains("--renew-index"));

        var workspace = assembly is null ? Workspace.ForProject(Directory.GetCurrentDirectory()) : Workspace.For(assembly);
        var chosen = await ChooseAsync(workspace, all ? null : slugs);

        return await RunAsync(workspace, chosen, options, new RealMachine(), Console.Out);
    }

    /// <summary>
    /// <c>--timeout</c>, in minutes: a whole number or a decimal one, above zero.
    /// </summary>
    /// <exception cref="CuelineException">It is not.</exception>
    internal static TimeSpan? Timeout(string? minutes)
    {
        if (minutes is null)
            return null;

        return double.TryParse(minutes, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) && value > 0 && value <= 24 * 60 * 7
            ? TimeSpan.FromMinutes(value)
            : throw new CuelineException($"--timeout takes the minutes one film may take, such as --timeout 90; '{minutes}' is not that.");
    }

    /// <summary>
    /// The films to make, in the order to make them: those named, as named (each once), or — for
    /// <paramref name="named"/> <c>null</c> — every story, in <see cref="Order"/>. A name no story
    /// publishes as stops the queue before anything is made.
    /// </summary>
    internal static async Task<IReadOnlyList<string>> ChooseAsync(Workspace workspace, IReadOnlyList<string>? named)
    {
        var stories = await workspace.StoriesAsync();

        if (named is null)
            return Order(stories, workspace.Config.Lines);

        var known = stories.Select(s => s.Slug).ToHashSet(StringComparer.Ordinal);
        var unknown = named.Where(s => !known.Contains(s)).Distinct(StringComparer.Ordinal).ToList();

        if (unknown.Count > 0)
            throw new RenderException(
                $"No story publishes as {string.Join(", ", unknown.Select(u => $"'{u}'"))}, so no film was made. " +
                $"The stories are: {string.Join(", ", known.Order(StringComparer.Ordinal))}.");

        return [.. named.Distinct(StringComparer.Ordinal)];
    }

    /// <summary>
    /// Every story in the order <c>--all</c> makes them: by line — the stories in no line first, then
    /// each line by name — then by place in the line (<c>Order</c>, which the films' numbers follow;
    /// the stories with none after those with one), then by slug.
    /// </summary>
    /// <param name="stories">Every story of the project.</param>
    /// <param name="lines">The project's <c>"lines"</c>, for the line a story that names none falls into.</param>
    public static IReadOnlyList<string> Order(IEnumerable<StoryEntry> stories, IReadOnlyDictionary<string, JsonObject> lines)
    {
        ArgumentNullException.ThrowIfNull(stories);
        ArgumentNullException.ThrowIfNull(lines);

        var fallback = FilmLines.Default(lines);

        return [.. stories
            .Select(s => (s.Slug, Order: s.Order ?? 0, Line: string.IsNullOrWhiteSpace(s.Line) ? fallback : s.Line))
            .OrderBy(s => s.Line is null ? 0 : 1)
            .ThenBy(s => s.Line, StringComparer.Ordinal)
            .ThenBy(s => s.Order > 0 ? 0 : 1)
            .ThenBy(s => s.Order)
            .ThenBy(s => s.Slug, StringComparer.Ordinal)
            .Select(s => s.Slug)];
    }

    /// <summary>Makes <paramref name="slugs"/> in <paramref name="workspace"/>, on <paramref name="machine"/>.</summary>
    internal static async Task<int> RunAsync(Workspace workspace, IReadOnlyList<string> slugs, QueueOptions options, IMachine machine, TextWriter output)
    {
        ArgumentNullException.ThrowIfNull(workspace);
        ArgumentNullException.ThrowIfNull(slugs);
        ArgumentNullException.ThrowIfNull(options);

        var film = options.Film;

        // Once, before the first film: a machine that cannot make one cannot make any.
        var isolated = await Render.CheckAsync(
            workspace, film.Language, film.Silent, film.FramesOnly, film.Isolated, film.Formats, film.Variant, machine);

        var control = new QueueControl(Path.Combine(workspace.Paths.Cache, StopFileName), options.StopOnError, options.Timeout);
        var began = DateTimeOffset.UtcNow;

        control.ClearStale(output);

        output.WriteLine($"queue      {slugs.Count} film(s){(isolated ? ", recorded in one Windows Sandbox" : string.Empty)}  in  {workspace.Root}");
        output.WriteLine($"queue      to stop after the film being made: create {control.StopFile}");

        var films = isolated
            ? await IsolatedAsync(workspace, slugs, options, machine, control, output)
            : await EachAsync(
                slugs,
                (slug, cancel) => Render.RunAsync(
                    workspace, slug, film.Language, film.Silent, film.Measure, film.FramesOnly, film.Flavours,
                    isolated: false, film.Formats, film.Variant, machine, prechecked: true, cancel, film.Strict),
                control,
                output);

        if (films.Any(f => f.Outcome == QueueOutcome.Ok))
        {
            // What each film's run left behind for pruning is in by now: once, for the whole queue.
            Speak.Prune(workspace);

            if (options.RenewIndex)
                FilmIndex.Renew(0, ["--renew-index"], workspace.Root);
        }

        Summary(films, output);
        Write(workspace, films, began, DateTimeOffset.UtcNow, output);

        return films.Any(f => f.Outcome == QueueOutcome.Failed) ? 1 : 0;
    }

    /// <summary>
    /// The queue itself: each film in turn, the STOP file and <c>--stop-on-error</c> looked at
    /// between films, each film under its <c>--timeout</c>, and nothing a film does ending the queue.
    /// </summary>
    /// <param name="slugs">The films, in order.</param>
    /// <param name="film">Makes one film; cancelled when its time is up.</param>
    /// <param name="control">The STOP file, <c>--stop-on-error</c> and <c>--timeout</c>.</param>
    /// <param name="output">Where the progress goes.</param>
    /// <param name="now">The clock; the real one when left out.</param>
    internal static async Task<IReadOnlyList<QueuedFilm>> EachAsync(
        IReadOnlyList<string> slugs,
        Func<string, CancellationToken, Task> film,
        QueueControl control,
        TextWriter output,
        Func<DateTimeOffset>? now = null)
    {
        ArgumentNullException.ThrowIfNull(slugs);
        ArgumentNullException.ThrowIfNull(film);
        ArgumentNullException.ThrowIfNull(control);

        now ??= () => DateTimeOffset.UtcNow;

        var films = new List<QueuedFilm>();

        for (var at = 0; at < slugs.Count; at++)
        {
            var slug = slugs[at];

            if (control.Halt(films, output) is { } halted)
            {
                films.AddRange(slugs.Skip(at).Select(s => new QueuedFilm(s, QueueOutcome.Skipped, TimeSpan.Zero, halted)));

                break;
            }

            output.WriteLine();
            output.WriteLine($"queue      [{at + 1}/{slugs.Count}] {slug}");

            var started = now();
            using var limit = control.Timeout is { } timeout ? new CancellationTokenSource(timeout) : new CancellationTokenSource();

            try
            {
                await film(slug, limit.Token);

                films.Add(new QueuedFilm(slug, QueueOutcome.Ok, now() - started, null));
            }
            catch (OperationCanceledException) when (limit.IsCancellationRequested)
            {
                films.Add(new QueuedFilm(slug, QueueOutcome.Failed, now() - started, TimedOut(control.Timeout!.Value)));
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                films.Add(new QueuedFilm(slug, QueueOutcome.Failed, now() - started, Reason(ex)));
            }

            var last = films[^1];

            output.WriteLine(last.Outcome == QueueOutcome.Ok
                ? $"queue      {slug}  ok  ({Duration(last.Duration)})"
                : $"queue      {slug}  FAILED  ({Duration(last.Duration)}) — {last.Reason}");
        }

        return films;
    }

}
