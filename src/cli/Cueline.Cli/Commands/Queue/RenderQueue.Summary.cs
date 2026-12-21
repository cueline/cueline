using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

using Cueline.Artifacts;
using Cueline.Render;

namespace Cueline.Cli.Commands;

internal static partial class RenderQueue
{
    /// <summary>The line every film is listed with in the summary, and the count above them.</summary>
    internal static void Summary(IReadOnlyList<QueuedFilm> films, TextWriter output)
    {
        ArgumentNullException.ThrowIfNull(films);
        ArgumentNullException.ThrowIfNull(output);

        var width = films.Select(f => f.Slug.Length).DefaultIfEmpty(0).Max();
        var total = films.Aggregate(TimeSpan.Zero, (sum, f) => sum + f.Duration);

        output.WriteLine();
        output.WriteLine(
            $"queue      {films.Count} film(s): {films.Count(f => f.Outcome == QueueOutcome.Ok)} ok, " +
            $"{films.Count(f => f.Outcome == QueueOutcome.Failed)} failed, {films.Count(f => f.Outcome == QueueOutcome.Skipped)} skipped  ({Duration(total)})");

        foreach (var film in films)
        {
            var outcome = film.Outcome switch
            {
                QueueOutcome.Ok => "ok",
                QueueOutcome.Failed => "FAILED",
                _ => "skipped",
            };
            var took = film.Outcome == QueueOutcome.Skipped ? "—" : Duration(film.Duration);

            output.WriteLine($"  {outcome,-8} {film.Slug.PadRight(width)}  {took,9}{(film.Reason is null ? string.Empty : $"  {film.Reason}")}");
        }
    }

    /// <summary>
    /// The summary as <c>queue.json</c> in the cache — the last queue only — and each film made or
    /// failed as <c>last-render.json</c> in its working folder.
    /// </summary>
    internal static void Write(Workspace workspace, IReadOnlyList<QueuedFilm> films, DateTimeOffset began, DateTimeOffset ended, TextWriter output)
    {
        ArgumentNullException.ThrowIfNull(workspace);
        ArgumentNullException.ThrowIfNull(films);

        var path = Path.Combine(workspace.Paths.Cache, SummaryFileName);
        var document = new QueueDocument(
            Stamp(began),
            Stamp(ended),
            films.Count(f => f.Outcome == QueueOutcome.Ok),
            films.Count(f => f.Outcome == QueueOutcome.Failed),
            films.Count(f => f.Outcome == QueueOutcome.Skipped),
            [.. films.Select(f => new QueueFilmDocument(f.Slug, f.Outcome, Math.Round(f.Duration.TotalSeconds, 1), f.Reason))]);

        Directory.CreateDirectory(workspace.Paths.Cache);
        File.WriteAllText(path, JsonSerializer.Serialize(document, Writing) + "\n");

        foreach (var film in films.Where(f => f.Outcome != QueueOutcome.Skipped))
            Remember(workspace.ArtifactsFor(film.Slug), film, ended);

        output.WriteLine($"queue      summary: {path}");
    }

    /// <summary>
    /// One film's last render, beside its working files: what <c>cueline describe</c> calls
    /// <c>"lastRender"</c>. Only where the story has a working folder already: a render refused before
    /// anything ran leaves nothing behind, this included.
    /// </summary>
    internal static void Remember(string work, QueuedFilm film, DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(film);

        if (!Directory.Exists(work))
            return;

        File.WriteAllText(
            Path.Combine(work, LastRenderFileName),
            JsonSerializer.Serialize(new LastRenderDocument(Stamp(at), film.Outcome == QueueOutcome.Ok, film.Reason, Math.Round(film.Duration.TotalSeconds, 1)), Writing) + "\n");
    }

    /// <summary>
    /// A single film's render, remembered as a queue's films are: <paramref name="render"/> runs, and
    /// its outcome is written beside the story's working files — then its exit code or its exception
    /// goes on as if nothing had been written.
    /// </summary>
    internal static async Task<int> RememberAsync(Workspace workspace, string slug, Func<Task<int>> render)
    {
        ArgumentNullException.ThrowIfNull(workspace);
        ArgumentNullException.ThrowIfNull(render);

        var started = DateTimeOffset.UtcNow;

        try
        {
            var code = await render();

            Remember(workspace.ArtifactsFor(slug), new QueuedFilm(slug, code == 0 ? QueueOutcome.Ok : QueueOutcome.Failed, DateTimeOffset.UtcNow - started, code == 0 ? null : $"exit code {code}"), DateTimeOffset.UtcNow);

            return code;
        }
        catch (Exception ex) when (ex is RenderException or CuelineException or ProjectConfigException)
        {
            Remember(workspace.ArtifactsFor(slug), new QueuedFilm(slug, QueueOutcome.Failed, DateTimeOffset.UtcNow - started, Reason(ex)), DateTimeOffset.UtcNow);

            throw;
        }
    }

    /// <summary>
    /// What <c>cueline describe</c> says about a story's last render — <c>{ "at", "ok", "reason" }</c> —
    /// or <c>null</c> when it has not been rendered since this was kept.
    /// </summary>
    internal static JsonObject? LastRender(string work)
    {
        var path = Path.Combine(work, LastRenderFileName);

        if (!File.Exists(path))
            return null;

        try
        {
            var last = JsonSerializer.Deserialize<LastRenderDocument>(File.ReadAllText(path), Writing);

            return last is null ? null : new JsonObject
            {
                ["at"] = last.At,
                ["ok"] = last.Ok,
                ["reason"] = last.Reason,
                ["seconds"] = last.Seconds,
            };
        }
        catch (Exception ex) when (ex is JsonException or IOException)
        {
            return null;
        }
    }

    /// <summary>Why a film failed, in one line: the first line of what it said.</summary>
    internal static string Reason(Exception ex)
        => ex is RenderException or CuelineException or ProjectConfigException
            ? OneLine(ex.Message)!
            : OneLine($"something went wrong inside Cueline itself — {ex.GetType().Name}: {ex.Message}")!;

    /// <summary>The first line of a message that has more, with what is left of it said to be left out.</summary>
    internal static string? OneLine(string? message)
    {
        if (message is null)
            return null;

        var lines = message.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        return lines.Length switch
        {
            0 => string.Empty,
            1 => lines[0],
            _ => $"{lines[0].TrimEnd(':')}: {string.Join("; ", lines[1..].Select(l => l.TrimStart('-', ' ')))}",
        };
    }

    /// <summary>The reason a film that ran out of time is given.</summary>
    internal static string TimedOut(TimeSpan timeout)
        => $"did not finish within {timeout.TotalMinutes.ToString("0.#", CultureInfo.InvariantCulture)} minute(s) (--timeout); its test run was ended with everything it started";

    /// <summary>A duration as people read it: 42s, 3m 05s, 1h 02m.</summary>
    internal static string Duration(TimeSpan span)
        => span.TotalHours >= 1 ? string.Create(CultureInfo.InvariantCulture, $"{(int)span.TotalHours}h {span.Minutes:00}m")
            : span.TotalMinutes >= 1 ? string.Create(CultureInfo.InvariantCulture, $"{(int)span.TotalMinutes}m {span.Seconds:00}s")
            : string.Create(CultureInfo.InvariantCulture, $"{(int)span.TotalSeconds}s");

    private static string Stamp(DateTimeOffset at) => at.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);

    private sealed record QueueDocument(
        string StartedAt, string FinishedAt, int Ok, int Failed, int Skipped, IReadOnlyList<QueueFilmDocument> Films);

    private sealed record QueueFilmDocument(string Slug, QueueOutcome Outcome, double Seconds, string? Reason);

    private sealed record LastRenderDocument(string At, bool Ok, string? Reason, double Seconds);
}
