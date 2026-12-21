// Also compiled, linked, into Cueline.Analyzers (netstandard2.0), so the build names a story the way
// the run does. Keep it to what netstandard2.0 has.
using System.Text;

namespace Cueline;

/// <summary>
/// Turns a class name into the identifier a story is published under.
/// <para>
/// A story normally declares nothing about itself: <c>HowToAddACustomer</c> becomes
/// <c>how-to-add-a-customer</c>, which is the folder the finished film lands in and the key the
/// catalog uses. One name, written once, in the place you were going to write it anyway.
/// </para>
/// <para>
/// The cost of that convenience is real and worth stating: <b>renaming the class renames the
/// published film.</b> A story that needs a stable identifier says so with
/// <c>[CuelineStory(Slug = "...")]</c> and stops caring what the class is called.
/// </para>
/// </summary>
public static class Slug
{
    /// <summary>
    /// Suffixes stripped before slugging. These are words people put on test classes to satisfy
    /// a naming convention, never words they mean as part of the film's name — nobody publishes
    /// a tutorial called "add customer scenario".
    /// </summary>
    private static readonly string[] Noise = ["Scenario", "Story", "Tests", "Test"];

    /// <summary>
    /// Derives a slug from a type name. Word boundaries follow the shape of the name rather than
    /// a dictionary: a lower-to-upper change starts a word (<c>AddCustomer</c> → <c>add-customer</c>),
    /// an acronym keeps its run and gives up its last letter to the word that follows
    /// (<c>AddHttpHeader</c> and <c>AddHTTPHeader</c> both → <c>add-http-header</c>), and digits
    /// stand on their own (<c>Set010</c> → <c>set-010</c>).
    /// </summary>
    public static string From(Type type)
        => From((type ?? throw new ArgumentNullException(nameof(type))).Name);

    /// <inheritdoc cref="From(Type)"/>
    public static string From(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("A story name cannot be empty.", nameof(name));

        var text = Trimmed(name.Trim());
        var slug = new StringBuilder(text.Length + 8);

        for (var i = 0; i < text.Length; i++)
        {
            if (i > 0 && StartsWord(text, i))
                slug.Append('-');

            slug.Append(char.ToLowerInvariant(text[i]));
        }

        return slug.ToString();
    }

    /// <summary>
    /// Strips one trailing noise word, and only one: <c>AddCustomerScenario</c> loses "Scenario",
    /// while a class genuinely called <c>Test</c> keeps its name rather than slugging to nothing.
    /// </summary>
    private static string Trimmed(string name)
    {
        foreach (var suffix in Noise)
        {
            if (name.Length > suffix.Length && name.EndsWith(suffix, StringComparison.Ordinal))
                return name.Substring(0, name.Length - suffix.Length);
        }

        return name;
    }

    private static bool StartsWord(string text, int i)
    {
        char previous = text[i - 1], current = text[i];

        if (char.IsDigit(current) != char.IsDigit(previous))
            return true;

        if (!char.IsUpper(current))
            return false;

        // A capital after anything that is not a capital always opens a word.
        if (!char.IsUpper(previous))
            return true;

        // Inside a run of capitals, only the last one opens a word — and only when a lower-case
        // letter follows it, which is what makes it the start of a word rather than more acronym.
        return i + 1 < text.Length && char.IsLower(text[i + 1]);
    }
}
