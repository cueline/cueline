namespace Cueline.Cli;

/// <summary>Reads the command line, the few ways this tool needs to.</summary>
internal static class Arguments
{
    /// <summary>
    /// The first argument that is neither an option nor an option's value. Anything starting with a
    /// dash is an option, never a folder: <c>cueline init -y</c> must not make a folder called <c>-y</c>.
    /// </summary>
    /// <param name="rest">The arguments after the command.</param>
    /// <param name="valued">The options that take a value, which is then skipped too.</param>
    public static string? Positional(string[] rest, params string[] valued)
    {
        ArgumentNullException.ThrowIfNull(rest);

        for (var i = 0; i < rest.Length; i++)
        {
            if (valued.Contains(rest[i]))
                i++;
            else if (!rest[i].StartsWith('-'))
                return rest[i];
        }

        return null;
    }

    /// <summary>
    /// Whether an argument names a built .NET assembly rather than a story: a <c>.dll</c> or <c>.exe</c>,
    /// or any file that is there. A slug is never either, so <c>cueline render my-story</c> is a story
    /// played through <c>"test.command"</c> and <c>cueline render bin/Stories.dll my-story</c> is not.
    /// </summary>
    public static bool IsAssembly(string argument)
    {
        ArgumentNullException.ThrowIfNull(argument);

        return argument.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)
            || argument.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
            || File.Exists(argument);
    }

    /// <summary>The value after <paramref name="name"/>, or <c>null</c> when the option is not there or has none.</summary>
    /// <param name="rest">The arguments after the command.</param>
    /// <param name="name">The option, with its dashes: <c>--lang</c>.</param>
    public static string? Option(string[] rest, string name)
    {
        ArgumentNullException.ThrowIfNull(rest);

        var at = Array.IndexOf(rest, name);

        return at >= 0 && at + 1 < rest.Length ? rest[at + 1] : null;
    }

    /// <summary>
    /// The language after <paramref name="name"/> in its canonical form (<c>pt_br</c> is <c>pt-BR</c>), or
    /// <c>null</c> when the option is not there or has no value.
    /// </summary>
    /// <param name="rest">The arguments after the command.</param>
    /// <param name="name">The option, with its dashes: <c>--lang</c>.</param>
    /// <exception cref="CuelineException">The value is not a language code.</exception>
    public static Language? Language(string[] rest, string name)
    {
        if (Option(rest, name) is not { } written)
            return null;

        return Cueline.Language.TryParse(written, out var language)
            ? language
            : throw new CuelineException($"{name} {written}: '{written}' is not a language code. Write it as en, pl or en-GB.");
    }

    /// <summary>Every value of an option that may be given more than once: <c>--export mkdocs --export docfx</c>.</summary>
    /// <param name="rest">The arguments after the command.</param>
    /// <param name="name">The option, with its dashes.</param>
    public static string[] Options(string[] rest, string name)
    {
        ArgumentNullException.ThrowIfNull(rest);

        return [.. rest.Select((value, at) => (value, at))
            .Where(o => o.value == name && o.at + 1 < rest.Length)
            .Select(o => rest[o.at + 1])];
    }
}
