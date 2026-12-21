using Cueline.Artifacts;
using Cueline.Render;

namespace Cueline.Cli;

/// <summary>
/// Reads a story's <c>steps.json</c> for the commands that make its film, with every language in it checked
/// once, here.
/// <para>
/// The file is a contract: a story played through <c>"test.command"</c> has it written by its own tests,
/// in TypeScript or any other language. A language that is not a code would otherwise surface deep inside
/// the cut, the guide or the lexicon check as a failure of Cueline's own, far from the file that is wrong.
/// The document keeps its languages as strings; everything after this reader may parse them and trust them.
/// </para>
/// </summary>
internal static class StepsReader
{
    /// <summary>The <c>steps.json</c> in <paramref name="folder"/>, its languages checked.</summary>
    /// <param name="folder">The story's working folder.</param>
    /// <exception cref="RenderException">The file names a language that is not a language code, or has no <c>"steps"</c>.</exception>
    public static StepsDocument Read(string folder)
    {
        var path = Path.Combine(folder, StepsFile.FileName);

        return Check(Json.Read<StepsDocument>(path), path);
    }

    /// <summary>
    /// <paramref name="steps"/>, read from <paramref name="path"/>, when every language it names — its
    /// languages, the keys of its titles and descriptions, and those of each step's lines — is a language code.
    /// </summary>
    /// <param name="steps">The document as it was read.</param>
    /// <param name="path">Where it was read from, for the message.</param>
    /// <exception cref="RenderException">
    /// A language that is not a language code, or no <c>"steps"</c>: the file, and the value, are named.
    /// </exception>
    public static StepsDocument Check(StepsDocument steps, string path)
    {
        ArgumentNullException.ThrowIfNull(steps);

        // The type says it is never null, but a writer of the contract in another language may leave it out.
        if (steps.Steps is null)
            throw new RenderException(
                $"{StepsFile.FileName} of '{steps.Slug}' ({path}) has no \"steps\"; " +
                "a steps file lists the story's steps, see docs/contract.");

        var named = (steps.Languages ?? [])
            .Concat(steps.Titles?.Keys ?? [])
            .Concat(steps.Descriptions?.Keys ?? [])
            .Concat(steps.Steps.SelectMany(s => s.Lines?.Keys ?? []));

        foreach (var written in named)
        {
            if (!Language.TryParse(written, out _))
                throw new RenderException(
                    $"{StepsFile.FileName} of '{steps.Slug}' ({path}) speaks in '{written}', which is not a language code; " +
                    "write a BCP 47 code such as \"en\" or \"pt-BR\".");
        }

        return steps;
    }
}
