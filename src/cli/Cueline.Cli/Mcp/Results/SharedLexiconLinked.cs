namespace Cueline.Cli.Mcp;

/// <summary>What shared_lexicon did.</summary>
/// <param name="File">The shared lexicon, in full.</param>
/// <param name="Created">Whether the file was made now; <c>false</c> when it was there and only linked.</param>
/// <param name="Linked">Whether it was added to <c>"lexiconFiles"</c> now; <c>false</c> when the project listed it already.</param>
/// <param name="Next">What the agent does with it.</param>
internal sealed record SharedLexiconLinked(string File, bool Created, bool Linked, string Next);
