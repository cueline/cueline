namespace Cueline.Cli;

/// <summary>
/// Where a command reads its answers from and writes its questions to, and whether anybody is there
/// to answer.
/// <para>
/// A command that asks questions has to be told apart from one that runs in a build: a question put
/// to a CI runner waits for ever, or reads an empty line and carries on with something nobody chose.
/// So a command asks only when <see cref="Interactive"/> says a person is at a keyboard; everywhere
/// else it takes its flags and defaults and says nothing it would have to wait for.
/// </para>
/// </summary>
internal sealed class Terminal(TextReader input, TextWriter output, bool interactive)
{
    /// <summary>
    /// The real console. Interactive when neither end is redirected and no CI system says it is
    /// running the command — GitHub Actions, Azure Pipelines and most others set <c>CI</c>.
    /// </summary>
    public static Terminal System => new(
        Console.In,
        Console.Out,
        !Console.IsInputRedirected && !Console.IsOutputRedirected
            && string.IsNullOrEmpty(Environment.GetEnvironmentVariable("CI"))
            && string.IsNullOrEmpty(Environment.GetEnvironmentVariable("TF_BUILD")));

    /// <summary>What a person types.</summary>
    public TextReader In { get; } = input ?? throw new ArgumentNullException(nameof(input));

    /// <summary>Where questions and reports go.</summary>
    public TextWriter Out { get; } = output ?? throw new ArgumentNullException(nameof(output));

    /// <summary>Whether a person is there to answer.</summary>
    public bool Interactive { get; } = interactive;

    /// <summary>
    /// Asks for a line of text. Enter alone — or the end of the input — takes <paramref name="fallback"/>;
    /// an answer <paramref name="check"/> refuses is asked for again, with the reason.
    /// </summary>
    public string Ask(string question, string fallback, Func<string, string?>? check = null)
    {
        while (true)
        {
            Out.Write(fallback.Length > 0 ? $"{question} [{fallback}]: " : $"{question}: ");

            var line = In.ReadLine();

            // The end of the input is not an answer. Taking the default there means a script that
            // pipes in three answers to ten questions gets the defaults for the other seven, rather
            // than a loop asking the same question of nobody.
            if (line is null)
            {
                Out.WriteLine();

                return fallback;
            }

            var answer = line.Trim();

            if (answer.Length == 0 && fallback.Length > 0)
                return fallback;

            var problem = check?.Invoke(answer);

            if (problem is null)
                return answer;

            Out.WriteLine($"  {problem}");
        }
    }

    /// <summary>
    /// Asks for one of a few named choices, listed with what each means. The answer may be the
    /// choice's name or its number; Enter takes the first, which is always the default.
    /// </summary>
    public string Choose(string question, IReadOnlyList<(string Name, string Meaning)> choices)
    {
        ArgumentNullException.ThrowIfNull(choices);

        Out.WriteLine(question);

        for (var i = 0; i < choices.Count; i++)
            Out.WriteLine($"  {i + 1}) {choices[i].Name,-12} {choices[i].Meaning}");

        return Ask("  Choose", choices[0].Name, answer =>
        {
            if (int.TryParse(answer, out var number) && number >= 1 && number <= choices.Count)
                return null;

            return choices.Any(c => string.Equals(c.Name, answer, StringComparison.OrdinalIgnoreCase))
                ? null
                : $"Type a number from 1 to {choices.Count}, or one of: {string.Join(", ", choices.Select(c => c.Name))}.";
        }) switch
        {
            var answer when int.TryParse(answer, out var number) => choices[number - 1].Name,
            var answer => choices.First(c => string.Equals(c.Name, answer, StringComparison.OrdinalIgnoreCase)).Name,
        };
    }

    /// <summary>
    /// Asks a yes-or-no question. Enter takes <paramref name="fallback"/>; the end of the input takes
    /// <paramref name="atEnd"/>, which is <paramref name="fallback"/> unless said otherwise — an
    /// installer asks with <c>atEnd: false</c>, so a closed input never counts as a yes.
    /// </summary>
    public bool Confirm(string question, bool fallback = true, bool? atEnd = null)
    {
        while (true)
        {
            Out.Write($"{question} {(fallback ? "(Y/n)" : "(y/N)")}: ");

            var line = In.ReadLine();

            if (line is null)
            {
                Out.WriteLine();

                return atEnd ?? fallback;
            }

            switch (line.Trim().ToLowerInvariant())
            {
                case "":
                    return fallback;
                case "y" or "yes":
                    return true;
                case "n" or "no":
                    return false;
                default:
                    Out.WriteLine("  Type y or n.");
                    break;
            }
        }
    }
}
