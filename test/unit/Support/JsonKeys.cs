using System.Text.Json.Serialization.Metadata;

namespace Cueline.Tests;

/// <summary>
/// The keys a System.Text.Json contract gives a type, as dotted paths: a map's own keys are <c>*</c>,
/// and a list's items share the list's path. The schema tests of <c>cueline.json</c> and of the
/// recording contract (linked into the conformance project) walk their types this one way, so what
/// counts as a key cannot drift between them.
/// </summary>
internal static class JsonKeys
{
    /// <summary>
    /// Walks <paramref name="type"/> and everything below it. <paramref name="keep"/> is told the path of
    /// each property that <paramref name="counts"/>, with the property, and the <c>*</c> path of each map,
    /// with none. A type already on the way down is not entered again, so a type that holds itself ends.
    /// </summary>
    /// <param name="infoOf">The contract of a type, as the caller's serializer options give it.</param>
    public static void Walk(
        Func<Type, JsonTypeInfo> infoOf,
        Type type,
        string? prefix,
        Func<JsonPropertyInfo, bool> counts,
        Action<string, JsonPropertyInfo?> keep,
        HashSet<Type> seen)
    {
        var info = infoOf(type);

        switch (info.Kind)
        {
            case JsonTypeInfoKind.Object when seen.Add(type):
                foreach (var property in info.Properties.Where(counts))
                {
                    var path = Join(prefix, property.Name);

                    keep(path, property);
                    Walk(infoOf, property.PropertyType, path, counts, keep, seen);
                }

                seen.Remove(type);
                break;

            case JsonTypeInfoKind.Dictionary:
                keep(Join(prefix, "*"), null);
                Walk(infoOf, info.ElementType!, Join(prefix, "*"), counts, keep, seen);
                break;

            case JsonTypeInfoKind.Enumerable:
                Walk(infoOf, info.ElementType!, prefix, counts, keep, seen);
                break;
        }
    }

    private static string Join(string? prefix, string name) => prefix is null ? name : $"{prefix}.{name}";
}
