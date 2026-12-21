using System.Text.Json.Nodes;

using Cueline.Artifacts;
using Cueline.Render;

namespace Cueline.Cli.Commands;

internal static partial class Describe
{
    private static JsonObject Story(Workspace workspace, DescribedStory described, string? number, string? language)
    {
        var steps = described.Steps;
        var languages = steps.Languages.Where(l => language is null || l == language).ToList();
        var scope = new ConfigScope(steps.Line, steps.Settings);
        var config = workspace.ConfigFor(scope);
        var pattern = config.Paths.Film;
        var paths = ProjectPaths.For(workspace.Root, config);
        // The slug and the languages as the story's steps.json names them, checked once for every film named here.
        var slug = StorySlug.Parse(steps.Slug);
        var films = languages.ToDictionary(l => l, l => FilmFiles.For(paths, pattern, slug, Language.Parse(l), number), StringComparer.Ordinal);
        var line = FilmLines.Resolve(workspace.Config, steps.Line);

        // The defaults "meta" declares for the story's line, as the film's manifest and the index have
        // them: a story read from an assembly or from the tests' steps.json may say only what it wrote.
        var meta = StoryChecks.WithDefaults(
            steps.Meta ?? new Dictionary<string, string>(), MetaDeclarations.For(workspace.Config, line));

        return new JsonObject
        {
            ["slug"] = steps.Slug,
            ["class"] = described.Class,
            ["type"] = described.Type,
            ["line"] = line,
            ["order"] = steps.Order,
            ["number"] = string.IsNullOrEmpty(number) ? null : number,
            ["titles"] = Texts(languages, l => steps.Titles.GetValueOrDefault(l)),

            // What the cut writes beside each film: the declared description, else the first paragraph said.
            ["descriptions"] = Texts(languages, l => FilmDescription.Text(steps, l)),
            ["languages"] = new JsonArray([.. languages.Select(l => (JsonNode)JsonValue.Create(l))]),
            ["meta"] = Texts(meta.Keys.Order(StringComparer.Ordinal), k => meta[k]),
            ["settings"] = Settings(steps.Settings),
            ["steps"] = Steps(steps, languages, films, pattern),
            ["files"] = Files(workspace, scope, slug, languages, films, number),
            ["measure"] = Measure(workspace, steps),
            ["lastRender"] = RenderQueue.LastRender(workspace.ArtifactsFor(steps.Slug)),
            ["problems"] = new JsonArray(),
        };
    }

    private static JsonArray Steps(
        StepsDocument steps, IReadOnlyList<string> languages, Dictionary<string, FilmFile> films, string? pattern)
    {
        var listed = new JsonArray();

        // Where each step starts in each finished film, as the cut wrote it beside the film; nothing
        // for a film not cut yet.
        var starts = languages.ToDictionary(
            l => l,
            l => FilmManifest.TryRead(films[l].Beside(FilmManifest.Suffix))?.Steps.ToDictionary(s => s.N, s => s.StartMs)
                 ?? [],
            StringComparer.Ordinal);

        foreach (var step in steps.Steps.Where(s => s.N is not null))
        {
            var n = step.N!.Value;
            var frames = new JsonObject();
            var startMs = new JsonObject();

            foreach (var language in languages)
            {
                if (starts[language].GetValueOrDefault(n) is { } at)
                    startMs[language] = at;
            }

            foreach (var language in languages)
            {
                var folder = FilmFiles.FramesFolder(films[language], pattern);
                var screen = Path.Combine(folder, StillsFile.ScreenName(n));
                var control = Path.Combine(folder, StillsFile.ControlName(n));

                frames[language] = new JsonObject
                {
                    ["screen"] = screen,
                    ["control"] = control,
                    ["exists"] = new JsonObject { ["screen"] = File.Exists(screen), ["control"] = File.Exists(control) },
                };
            }

            listed.Add(new JsonObject
            {
                ["n"] = n,
                ["chapter"] = Texts(languages, l => step.Lines?.GetValueOrDefault(l)?.Chapter),
                ["narration"] = Texts(languages, l => step.Lines?.GetValueOrDefault(l)?.Cues is { Count: > 0 } cues
                    ? string.Join("\n\n", cues)
                    : null),
                ["frames"] = frames,
                ["startMs"] = startMs,
            });
        }

        return listed;
    }

    private static JsonObject Files(
        Workspace workspace, ConfigScope scope, StorySlug slug, IReadOnlyList<string> languages,
        Dictionary<string, FilmFile> films, string? number)
    {
        // Each variant is cut into a place of its own choosing: its settings laid over the story's.
        var variants = workspace.Config.Variants.Keys.Order(StringComparer.Ordinal)
            .Select(name =>
            {
                var config = workspace.ConfigFor(scope with { Variant = name });

                return (Name: name, Config: config, Paths: ProjectPaths.For(workspace.Root, config));
            })
            .ToList();

        var files = new JsonObject();

        foreach (var language in languages)
        {
            var film = films[language].Film;
            var vtt = films[language].Beside(FilmFile.Subtitles);
            var description = Path.Combine(films[language].Folder, films[language].Name + FilmDescription.Extension);
            var cuts = new JsonObject();
            var cutsExist = new JsonObject();

            foreach (var variant in variants)
            {
                var placed = FilmFiles.For(variant.Paths, variant.Config.Paths.Film, slug, Language.Parse(language), number);
                var cut = Path.Combine(placed.Folder, Cut.VariantName(placed, films[language], variant.Name) + ".mp4");

                cuts[variant.Name] = cut;
                cutsExist[variant.Name] = File.Exists(cut);
            }

            files[language] = new JsonObject
            {
                ["film"] = film,
                ["vtt"] = vtt,
                ["description"] = description,
                ["variants"] = cuts,
                ["exists"] = new JsonObject
                {
                    ["film"] = File.Exists(film),
                    ["vtt"] = File.Exists(vtt),
                    ["description"] = File.Exists(description),
                    ["variants"] = cutsExist,
                },
            };
        }

        return files;
    }

    private static JsonObject Texts(IEnumerable<string> keys, Func<string, string?> text)
    {
        var texts = new JsonObject();

        foreach (var key in keys)
        {
            if (text(key) is { } value)
                texts[key] = value;
        }

        return texts;
    }
}
