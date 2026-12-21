using System.Collections.Concurrent;
using System.Collections.Immutable;

using Cueline.Artifacts;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Cueline.Analyzers;

/// <summary>
/// Checks every story in the project against <c>cueline.json</c> while it compiles — see
/// <c>docs/meta/README.md</c> for each code. The checks are <see cref="StoryChecks"/>, the same ones
/// <c>cueline stories</c> runs; this only finds the stories, reads their attributes and says where.
/// <para>
/// The file comes in as an additional file named <c>cueline.json</c>, which Cueline's
/// buildTransitive props add from the project's folder or the nearest above it. Without one, only
/// what needs no file is checked: the keys and values of <c>[CuelineSetting]</c>.
/// </para>
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class StoryAnalyzer : DiagnosticAnalyzer
{
    private const string Category = "Cueline";

    private const string Help = "https://github.com/cueline/cueline/blob/main/docs/meta/README.md#";

    internal static readonly DiagnosticDescriptor MissingMeta = Rule(StoryCodes.MissingMeta, "A required meta is missing");

    internal static readonly DiagnosticDescriptor UnknownMeta = Rule(StoryCodes.UnknownMeta, "The meta is not declared in cueline.json");

    internal static readonly DiagnosticDescriptor MetaValue = Rule(StoryCodes.MetaValue, "The meta value is not allowed");

    internal static readonly DiagnosticDescriptor MetaType = Rule(StoryCodes.MetaType, "The meta value is not of the declared type");

    internal static readonly DiagnosticDescriptor MetaDeclaration = Rule(StoryCodes.MetaDeclaration, "A meta declaration in cueline.json contradicts itself", end: true);

    internal static readonly DiagnosticDescriptor UnknownSetting = Rule(StoryCodes.UnknownSetting, "The setting does not exist, or a story cannot set it");

    internal static readonly DiagnosticDescriptor SettingValue = Rule(StoryCodes.SettingValue, "The setting cannot take the value");

    internal static readonly DiagnosticDescriptor UnknownLine = Rule(StoryCodes.UnknownLine, "The line does not exist in cueline.json");

    internal static readonly DiagnosticDescriptor SameOrder = Rule(StoryCodes.SameOrder, "Two stories of one line have the same Order", end: true);

    private static readonly ImmutableDictionary<string, DiagnosticDescriptor> ByCode = new[]
    {
        MissingMeta, UnknownMeta, MetaValue, MetaType, MetaDeclaration, UnknownSetting, SettingValue, UnknownLine, SameOrder,
    }.ToImmutableDictionary(d => d.Id);

    /// <inheritdoc/>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = ByCode.Values.OrderBy(d => d.Id, StringComparer.Ordinal).ToImmutableArray();

    /// <inheritdoc/>
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(Start);
    }

    private static void Start(CompilationStartAnalysisContext context)
    {
        var compilation = context.Compilation;

        if (compilation.GetTypeByMetadataName("Cueline.Step") is not { } step)
            return;

        var known = new Attributes(
            compilation.GetTypeByMetadataName("Cueline.CuelineStoryAttribute"),
            compilation.GetTypeByMetadataName("Cueline.CuelineMetaAttribute"),
            compilation.GetTypeByMetadataName("Cueline.CuelineSettingAttribute"));
        var steps = compilation.GetSpecialType(SpecialType.System_Collections_Generic_IEnumerable_T).Construct(step);
        var project = Project(context.Options.AdditionalFiles, context.CancellationToken);
        var ordered = new ConcurrentBag<(OrderedStory Story, Location Where)>();

        context.RegisterSymbolAction(
            symbol =>
            {
                if (symbol.Symbol is INamedTypeSymbol type && IsStory(type, steps))
                    Story(symbol, type, known, project, ordered);
            },
            SymbolKind.NamedType);

        if (project is null)
            return;

        context.RegisterCompilationEndAction(end =>
        {
            var file = Location.Create(project.Path, default, default);
            var said = new HashSet<string>(StringComparer.Ordinal);

            foreach (var line in new string?[] { null }.Concat(project.Lines))
            {
                var declared = project.MetaFor(line);

                // A line that changes nothing about a declaration repeats the file's problem; say it once.
                // The same declarations checked without the line say it in the file's words.
                foreach (var (problem, plain) in StoryChecks.Declarations(declared, line).Zip(StoryChecks.Declarations(declared), (problem, plain) => (problem, plain)))
                {
                    if (said.Add(plain.Message))
                        end.ReportDiagnostic(Diagnostic.Create(ByCode[problem.Code], file, problem.Message));
                }
            }

            if (!project.Numbered)
                return;

            var where = ordered.GroupBy(o => o.Story.Slug, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.First().Where, StringComparer.Ordinal);

            foreach (var problem in StoryChecks.Orders(ordered.Select(o => o.Story)))
            {
                if (problem.Subject is { } slug && where.TryGetValue(slug, out var location))
                    end.ReportDiagnostic(Diagnostic.Create(ByCode[problem.Code], location, problem.Message));
            }
        });
    }

    private static void Story(
        SymbolAnalysisContext context,
        INamedTypeSymbol type,
        Attributes known,
        ProjectFile? project,
        ConcurrentBag<(OrderedStory, Location)> ordered)
    {
        var declared = Declared.Read(type, known);
        var at = type.Locations.FirstOrDefault(l => l.IsInSource) ?? Location.None;

        CheckSettings(context, declared, at);

        if (project is null)
            return;

        if (!project.Resolve(declared.Line, out var line))
        {
            Report(context, StoryChecks.Line(declared.Slug, declared.Line, project.Lines)!, Where(declared.Story, at, "Line"));

            return;
        }

        CheckMeta(context, declared, project.MetaFor(line), line, at);

        if (project.Numbered)
            ordered.Add((new OrderedStory(declared.Slug, line, declared.Order), declared.Story is null ? at : Where(declared.Story, at, "Order")));
    }

    private static void CheckSettings(SymbolAnalysisContext context, Declared declared, Location at)
    {
        foreach (var (key, value, attribute) in declared.Settings)
        {
            var problem = StoryChecks.Setting(GeneratedSettingKeys.All, key, value, out var found);

            if (problem is null && value is not null && found?.Kind == SettingKind.Json && !LenientJson.TryParse(value, out _, out var why))
                problem = StoryChecks.NotJson(key, value, why);

            if (problem is not null)
                Report(context, problem, Where(attribute, at));
        }
    }

    private static void CheckMeta(
        SymbolAnalysisContext context, Declared declared, IReadOnlyDictionary<string, MetaDeclaration> meta, string? line, Location at)
    {
        var saying = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var (name, value, attribute) in declared.Meta)
        {
            if (saying.ContainsKey(name))
                continue;

            saying[name] = value;

            if (StoryChecks.MetaValue(declared.Slug, name, value, meta, line) is { } problem)
                Report(context, problem, Where(attribute, at));
        }

        foreach (var problem in StoryChecks.MissingMeta(declared.Slug, saying, meta, line))
            Report(context, problem, at);
    }

    /// <summary>
    /// Whether a type tells a story as <c>StoryReader.Describes</c> decides it: a class that can be
    /// made, with a <c>Story()</c> of its own or inherited that returns steps.
    /// </summary>
    private static bool IsStory(INamedTypeSymbol type, INamedTypeSymbol steps)
    {
        if (type.TypeKind != TypeKind.Class || type.IsAbstract || type.IsStatic || type.IsUnboundGenericType || type.TypeParameters.Length > 0)
            return false;

        for (var current = type; current is not null; current = current.BaseType)
        {
            foreach (var member in current.GetMembers("Story"))
            {
                if (member is IMethodSymbol { IsStatic: false, Parameters.Length: 0, MethodKind: MethodKind.Ordinary } method
                    && (SymbolEqualityComparer.Default.Equals(method.ReturnType, steps)
                        || method.ReturnType.AllInterfaces.Contains(steps, SymbolEqualityComparer.Default)))
                    return true;
            }
        }

        return false;
    }

    private static ProjectFile? Project(ImmutableArray<AdditionalText> files, CancellationToken cancellation)
    {
        foreach (var file in files)
        {
            if (!string.Equals(Path.GetFileName(file.Path), "cueline.json", StringComparison.OrdinalIgnoreCase))
                continue;

            if (file.GetText(cancellation)?.ToString() is { } text)
                return ProjectFile.Read(file.Path, text);
        }

        return null;
    }

    private static void Report(SymbolAnalysisContext context, StoryProblem problem, Location where)
        => context.ReportDiagnostic(Diagnostic.Create(ByCode[problem.Code], where, problem.Message));

    /// <summary>The attribute in the source — or its named argument, when it has one by that name — else <paramref name="fallback"/>.</summary>
    private static Location Where(AttributeData? attribute, Location fallback, string? argument = null)
    {
        if (attribute?.ApplicationSyntaxReference?.GetSyntax() is not AttributeSyntax syntax)
            return fallback;

        var named = argument is null
            ? null
            : syntax.ArgumentList?.Arguments.FirstOrDefault(a => a.NameEquals?.Name.Identifier.ValueText == argument);

        return (named ?? (SyntaxNode)syntax).GetLocation();
    }

    private static bool Is(AttributeData attribute, INamedTypeSymbol? type)
        => type is not null && SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, type);

    private static DiagnosticDescriptor Rule(string code, string title, bool end = false)
        => new(
            code,
            title,
            "{0}",
            Category,
            DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            helpLinkUri: Help + code.ToLowerInvariant(),
            customTags: end ? [WellKnownDiagnosticTags.CompilationEnd] : []);

    /// <summary>What a story class says about itself in its attributes.</summary>
    private sealed class Declared
    {
        public string Slug { get; private set; } = string.Empty;

        public string? Line { get; private set; }

        public int Order { get; private set; }

        public AttributeData? Story { get; private set; }

        public List<(string Name, string Value, AttributeData Attribute)> Meta { get; } = [];

        public List<(string Key, string? Value, AttributeData Attribute)> Settings { get; } = [];

        public static Declared Read(INamedTypeSymbol type, Attributes known)
        {
            var declared = new Declared();
            string? slug = null;

            foreach (var attribute in type.GetAttributes())
            {
                if (Is(attribute, known.Story))
                    slug = declared.ReadStory(attribute);
                else if (Is(attribute, known.Meta) && Named(attribute) is { } meta && meta.Value is string value)
                    declared.Meta.Add((meta.Name, value, attribute));
                else if (Is(attribute, known.Setting) && Named(attribute) is { } setting)
                    declared.Settings.Add((setting.Name, setting.Value as string, attribute));
            }

            declared.Slug = string.IsNullOrWhiteSpace(slug) ? Cueline.Slug.From(type.Name) : slug!;

            return declared;
        }

        /// <summary>Reads [CuelineStory]'s named arguments, and hands back the slug it gives, if any.</summary>
        private string? ReadStory(AttributeData attribute)
        {
            string? slug = null;

            Story = attribute;

            foreach (var argument in attribute.NamedArguments)
            {
                switch (argument.Key)
                {
                    case "Slug":
                        slug = argument.Value.Value as string;
                        break;
                    case "Line":
                        Line = (argument.Value.Value as string)?.Trim();
                        break;
                    case "Order":
                        Order = argument.Value.Value is int number ? number : 0;
                        break;
                }
            }

            return slug;
        }

        /// <summary>A name and a value, as [CuelineMeta] and [CuelineSetting] take them; <c>null</c> without a name.</summary>
        private static (string Name, object? Value)? Named(AttributeData attribute)
            => attribute.ConstructorArguments.Length == 2
                && attribute.ConstructorArguments[0].Value is string name && !string.IsNullOrWhiteSpace(name)
                ? (name.Trim(), attribute.ConstructorArguments[1].Value)
                : null;
    }

    private sealed class Attributes(INamedTypeSymbol? story, INamedTypeSymbol? meta, INamedTypeSymbol? setting)
    {
        public INamedTypeSymbol? Story { get; } = story;

        public INamedTypeSymbol? Meta { get; } = meta;

        public INamedTypeSymbol? Setting { get; } = setting;
    }
}
