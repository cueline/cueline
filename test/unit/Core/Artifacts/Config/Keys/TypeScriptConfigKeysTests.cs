using Cueline.Artifacts;

namespace Cueline.Tests;

/// <summary>
/// The TypeScript package lays a story's line and settings over cueline.json itself, with a copy of
/// <see cref="ConfigKeys"/> — which keys exist, what each is read as and how far it reaches. This holds
/// the copy to the table.
/// </summary>
public sealed class TypeScriptConfigKeysTests
{
    private const string Start = "// <keys>";
    private const string End = "// </keys>";

    /// <summary>
    /// Why: a TypeScript story and a .NET story with the same line and the same settings must be
    /// recorded with the same settings, and the command line cuts both with the .NET table. A key added
    /// to cueline.json, or one whose reach changes, has to reach packages/e2e/src/core/config-keys.ts
    /// too, or a TypeScript story is refused — or worse, allowed — a setting the .NET side treats
    /// otherwise. On a difference the message holds the lines to paste.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void The_typescript_key_table_is_the_dotnet_one()
    {
        var file = Path.Combine(Repository(), "packages", "e2e", "src", "core", "config-keys.ts");
        var text = File.ReadAllText(file).Replace("\r\n", "\n", StringComparison.Ordinal);
        var from = text.IndexOf(Start, StringComparison.Ordinal);
        var to = text.IndexOf(End, StringComparison.Ordinal);

        Assert.True(from >= 0 && to > from, $"'{file}' has no {Start} ... {End} block.");

        var written = text[(from + Start.Length)..to]
            .Split('\n')
            .Select(l => l.Trim())
            .Where(l => l.Length > 0)
            .ToList();
        var expected = ConfigKeys.All.Select(Row).ToList();

        Assert.True(
            expected.SequenceEqual(written),
            $"'{file}' is not ConfigKeys. Put this between {Start} and {End}:\n" +
            string.Join("\n", expected.Select(l => "  " + l)));
    }

    private static string Row(ConfigKey key)
    {
        var kind = key.Type == typeof(string) ? "string"
            : key.Type == typeof(bool) ? "bool"
            : key.Type == typeof(int) || key.Type == typeof(long) || key.Type == typeof(double)
                || key.Type == typeof(float) || key.Type == typeof(decimal) ? "number"
            : "json";

        return $"['{key.Path}', '{kind}', '{key.Shape.ToString().ToLowerInvariant()}', '{key.Reach.ToString().ToLowerInvariant()}'],";
    }

    private static string Repository() => SourceTree.Root;
}
