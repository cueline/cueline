using System.Text.Json;

namespace Cueline.Render.Speech;

/// <summary>
/// Where speech keys are found: <c>dotnet user-secrets</c> first — the store <c>"secretsId"</c> names,
/// then the store <c>cueline</c> — and the environment last, because a store is chosen on purpose and an
/// environment variable is often left over from another project.
/// <para>
/// One name per key, as the variable and as the store's entry. Keys never go in <c>cueline.json</c> and
/// are never printed: messages name the setting, never its value.
/// </para>
/// </summary>
internal sealed class SpeechSecrets
{
    /// <summary>The store read on every machine, whatever the project says.</summary>
    public const string DefaultStore = "cueline";

    /// <summary>The name of the file each store keeps its values in, as <c>dotnet user-secrets</c> writes it.</summary>
    public const string FileName = "secrets.json";

    private readonly Func<string, string?> _environment;
    private readonly IReadOnlyList<string> _stores;
    private readonly string _root;
    private Dictionary<string, Dictionary<string, string>>? _loaded;

    /// <summary>Reads the real environment and the real user-secrets folder.</summary>
    /// <param name="secretsId">One more store to read before <see cref="DefaultStore"/>, or <c>null</c>.</param>
    public SpeechSecrets(string? secretsId)
        : this(secretsId, Environment.GetEnvironmentVariable, UserSecretsRoot)
    {
    }

    /// <summary>Reads what it is given — the constructor tests use.</summary>
    public SpeechSecrets(string? secretsId, Func<string, string?> environment, string userSecretsRoot)
    {
        _environment = environment ?? throw new ArgumentNullException(nameof(environment));
        _root = userSecretsRoot ?? throw new ArgumentNullException(nameof(userSecretsRoot));
        _stores = string.IsNullOrWhiteSpace(secretsId) || secretsId.Trim() == DefaultStore
            ? [DefaultStore]
            : [secretsId.Trim(), DefaultStore];
    }

    /// <summary>The store named in <c>cueline.json</c>, if any.</summary>
    public string? SecretsId => _stores.Count > 1 ? _stores[0] : null;

    /// <summary>
    /// Where <c>dotnet user-secrets</c> keeps its stores on this machine:
    /// <c>%APPDATA%\Microsoft\UserSecrets</c> on Windows, <c>~/.microsoft/usersecrets</c> elsewhere.
    /// </summary>
    public static string UserSecretsRoot
        => OperatingSystem.IsWindows()
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Microsoft", "UserSecrets")
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".microsoft", "usersecrets");

    /// <summary>
    /// The value, or <c>null</c> when it is nowhere. Sources are read in order — the store
    /// <c>"secretsId"</c> names, the store <c>cueline</c>, the environment — and within each the
    /// Cueline's name before the service's own.
    /// </summary>
    public string? Find(Secret secret)
    {
        ArgumentNullException.ThrowIfNull(secret);

        foreach (var source in Sources())
        {
            if (FindIn(source.Read, secret) is { } found)
                return found;
        }

        return null;
    }

    /// <summary>
    /// Two values that only work together — a key and the region it belongs to — taken from the
    /// <b>same</b> source, never one from each.
    /// <para>
    /// A key from a project's store with a region left in the environment by another project is a
    /// key sent to the wrong region: refused at best, and the reason invisible. The first source
    /// that has <paramref name="first"/> must also have <paramref name="second"/>, or the message
    /// says which source is short of what.
    /// </para>
    /// </summary>
    public (string First, string Second) RequirePair(Secret first, Secret second, string firstExample = "<value>", string secondExample = "<value>")
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);

        foreach (var source in Sources())
        {
            if (FindIn(source.Read, first) is not { } a)
                continue;

            return FindIn(source.Read, second) is { } b
                ? (a, b)
                : throw new RenderException(
                    $"The {first.What} was found in {source.Name}, but the {second.What} is not there. Both have to " +
                    $"come from the same place: add {second.Name} to {source.Name} too.");
        }

        throw new RenderException(
            $"{Missing(first, firstExample)} The {second.What} goes in the same place, as {second.Name} ({secondExample}).");
    }

    /// <summary>The value, or a message that says exactly where to put it.</summary>
    public string Require(Secret secret, string example = "<value>")
        => Find(secret) ?? throw new RenderException(Missing(secret, example));

    private IEnumerable<(string Name, Func<string, string?> Read)> Sources()
    {
        foreach (var store in _stores)
        {
            var values = Load().TryGetValue(store, out var found) ? found : null;

            if (values is not null)
                yield return ($"the user-secrets store '{store}'", name => values.TryGetValue(name, out var value) ? value : null);
        }

        yield return ("the environment", _environment);
    }

    private static string? FindIn(Func<string, string?> read, Secret secret)
        => Clean(read(secret.Name)) ?? (secret.Vendor is { } vendor ? Clean(read(vendor)) : null);

    /// <summary>The message for a key that is nowhere: its name, and the two places it can go.</summary>
    public string Missing(Secret secret, string example = "<value>")
    {
        ArgumentNullException.ThrowIfNull(secret);

        var store = SecretsId is { } id ? $" (or --id {id}, the store \"secretsId\" names)" : string.Empty;

        return
            $"No {secret.What}. Set the environment variable {secret.Name}, or keep it for every project " +
            $"on this machine with: dotnet user-secrets set {secret.Name} {example} --id {DefaultStore}{store}. " +
            "The \"Voices\" page of the documentation (docs/narration.md) says where to get one.";
    }

    private Dictionary<string, Dictionary<string, string>> Load()
    {
        if (_loaded is not null)
            return _loaded;

        _loaded = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);

        foreach (var store in _stores)
        {
            var file = Path.Combine(_root, store, FileName);

            if (!File.Exists(file))
                continue;

            var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            try
            {
                using var document = JsonDocument.Parse(File.ReadAllText(file), new JsonDocumentOptions
                {
                    CommentHandling = JsonCommentHandling.Skip,
                    AllowTrailingCommas = true,
                });

                if (document.RootElement.ValueKind == JsonValueKind.Object)
                {
                    foreach (var property in document.RootElement.EnumerateObject())
                    {
                        if (property.Value.ValueKind is JsonValueKind.String or JsonValueKind.Number)
                            values[property.Name] = property.Value.ToString();
                    }
                }
            }
            catch (JsonException ex)
            {
                // The file is named, its contents are not: they are somebody's keys.
                throw new RenderException($"The user-secrets store '{store}' ({file}) is not valid JSON: {ex.Message}", ex);
            }

            _loaded[store] = values;
        }

        return _loaded;
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
