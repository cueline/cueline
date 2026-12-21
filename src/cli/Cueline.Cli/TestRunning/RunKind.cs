namespace Cueline.Cli;

/// <summary>What a run of a story is for, which decides how it is told to play and what it leaves behind.</summary>
public enum RunKind
{
    /// <summary>Filmed: a recording and its timeline.</summary>
    Record,

    /// <summary>Played once unfilmed, to time each action.</summary>
    Measure,

    /// <summary>Photographed step by step for the written guide, with no film: <c>--frames-only</c>.</summary>
    Frames,

    /// <summary>
    /// Read without being played: <c>steps.json</c> written by the test itself. Only for stories played
    /// through <c>"test.command"</c> — a .NET story is read out of its assembly instead.
    /// </summary>
    Describe,
}
