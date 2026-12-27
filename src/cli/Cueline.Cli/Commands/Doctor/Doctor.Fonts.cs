using Cueline.Artifacts;

namespace Cueline.Cli.Commands;

internal static partial class Doctor
{
    /// <summary>
    /// A hint for every font the brand names (<c>"brand.fonts"</c>) that <c>"requires.fonts"</c> does not:
    /// the cards are set in it, and a machine without it draws them in a fallback face without a word.
    /// A hint and not a fix — nothing is added on the project's behalf.
    /// </summary>
    public static IReadOnlyList<string> BrandFonts(BrandEntry brand, IReadOnlyList<string> required)
    {
        ArgumentNullException.ThrowIfNull(brand);
        ArgumentNullException.ThrowIfNull(required);

        return [.. new[] { brand.Fonts.Heading, brand.Fonts.Body }
            .OfType<string>()
            .Select(f => f.Trim())
            .Where(f => f.Length > 0 && !required.Any(r => string.Equals(r?.Trim(), f, StringComparison.OrdinalIgnoreCase)))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(f => $"font             hint — \"{f}\" (\"brand.fonts\") is not in \"requires.fonts\"; add it there so doctor and render check this machine has it")];
    }

    /// <summary>What doctor names as the fix for a font the project requires and the machine lacks.</summary>
    public static string FixFont(string family)
        => $"install the font \"{family}\" on this machine (for you or for every user), or take it out of \"requires.fonts\" in cueline.json";

    /// <summary>
    /// The fonts of <c>"requires.fonts"</c> the machine lacks — or <c>null</c> when the machine
    /// cannot say which fonts it has, and so nothing can be said to be missing.
    /// </summary>
    public static IReadOnlyList<string>? MissingFonts(IReadOnlyList<string> required, IMachine machine)
    {
        ArgumentNullException.ThrowIfNull(required);
        ArgumentNullException.ThrowIfNull(machine);

        if (required.Count == 0)
            return [];

        return machine.Fonts() is { } installed ? InstalledFonts.Missing(required, installed) : null;
    }

    /// <summary>
    /// The fonts the project requires, one line each; nothing at all for a project that requires none.
    /// Checked on this machine also for <c>--isolated</c>: the cut, which draws and photographs the
    /// cards, runs here.
    /// </summary>
    private static List<DoctorFix> Fonts(IReadOnlyList<string> required, IMachine machine, TextWriter output, out bool blocked)
    {
        blocked = false;

        var wanted = required.Where(f => !string.IsNullOrWhiteSpace(f)).Select(f => f.Trim()).ToList();

        if (wanted.Count == 0)
            return [];

        var missing = MissingFonts(wanted, machine);

        if (missing is null)
        {
            blocked = machine.FontsBlocked();
            output.WriteLine(blocked
                ? $"fonts            {ReadBlocked} ({string.Join(", ", wanted)} required)"
                : $"fonts            not checked — this machine cannot say which fonts it has ({string.Join(", ", wanted)} required)");

            return [];
        }

        var fixes = new List<DoctorFix>();

        foreach (var family in wanted.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (!missing.Contains(family, StringComparer.OrdinalIgnoreCase))
            {
                output.WriteLine($"font             {family}  found");
                continue;
            }

            output.WriteLine($"font             MISSING — \"{family}\" (\"requires.fonts\") is not installed: pages and cards would be drawn in another face");
            fixes.Add(Fix(output, FixFont(family)));
        }

        return fixes;
    }

    private static string Missing(string folder) => Directory.Exists(folder) ? string.Empty : "  (not created yet)";
}
