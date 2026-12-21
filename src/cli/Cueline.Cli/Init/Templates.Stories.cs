using System.Globalization;
using System.Text;

namespace Cueline.Cli;

/// <summary>
/// The two stories <c>cueline init</c> can write — a start on your own application, in a browser or on
/// the desktop — and what they say, in every language the project ships.
/// </summary>
internal static partial class Templates
{
    /// <summary>
    /// What the scaffold's stories say. English always; a few other languages already translated, so a
    /// project made for English and Polish narrates its first film in both. Any other language gets
    /// the English sentence marked /* translate */ — a film with the wrong words in it is a better
    /// start than one that will not render.
    /// </summary>
    private static readonly Dictionary<string, Dictionary<string, string>> Sentences = new(StringComparer.Ordinal)
    {
        ["chapter"] = new(StringComparer.Ordinal)
        {
            ["en"] = "How to get started",
            ["pl"] = "Jak zacząć",
            ["de"] = "So fangen Sie an",
            ["fr"] = "Pour commencer",
            ["es"] = "Cómo empezar",
        },
        ["page"] = new(StringComparer.Ordinal)
        {
            ["en"] = "This is the page the story is about.",
            ["pl"] = "To jest strona, o której jest ta historia.",
            ["de"] = "Um diese Seite geht es in der Geschichte.",
            ["fr"] = "Voici la page dont parle cette histoire.",
            ["es"] = "Esta es la página de la que trata la historia.",
        },
        ["application"] = new(StringComparer.Ordinal)
        {
            ["en"] = "This is the application the story is about.",
            ["pl"] = "To jest aplikacja, o której jest ta historia.",
            ["de"] = "Um diese Anwendung geht es in der Geschichte.",
            ["fr"] = "Voici l'application dont parle cette histoire.",
            ["es"] = "Esta es la aplicación de la que trata la historia.",
        },
        ["each-step"] = new(StringComparer.Ordinal)
        {
            ["en"] = "Each step does one thing, with one sentence over it.",
            ["pl"] = "Każdy krok robi jedną rzecz i ma nad sobą jedno zdanie.",
            ["de"] = "Jeder Schritt tut eine Sache, mit einem Satz dazu.",
            ["fr"] = "Chaque étape ne fait qu'une chose, avec une phrase pour la dire.",
            ["es"] = "Cada paso hace una cosa, con una frase encima.",
        },
    };

    /// <summary><c>.Chapter(…)</c> or <c>.Cue(…)</c> once per language, under a C# step.</summary>
    private static string Say(string method, IReadOnlyList<string> languages, params string[] keys)
        => Said(method, languages, keys, Literal, indent: 12);

    /// <summary>
    /// A call once per language, each on its own line, indented to sit under the step it belongs to,
    /// with <c>/* translate */</c> before English where the sentence has not been translated.
    /// </summary>
    private static string Said(string method, IReadOnlyList<string> languages, string[] keys, Func<string, string> literal, int indent)
    {
        var text = new StringBuilder();

        foreach (var language in languages)
        {
            // The options hold their languages canonical, as cueline.json will.
            var primary = Language.Parse(language).Primary;
            var translated = keys.All(k => Sentences[k].ContainsKey(primary));
            var said = string.Join(", ", keys.Select(k => literal(Sentences[k].GetValueOrDefault(primary) ?? Sentences[k]["en"])));

            // A block comment, never a line comment: the comma or the closing bracket that follows the
            // chain is written on the same line, and "// translate" would swallow it.
            text.Append(CultureInfo.InvariantCulture, $"\n{new string(' ', indent)}.{method}({literal(language)}, {(translated ? string.Empty : "/* translate */ ")}{said})");
        }

        return text.ToString();
    }

    private static string Literal(string text) => "\"" + text.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal) + "\"";

    /// <summary>The story, for the target and the start chosen.</summary>
    public static string StoryFor(InitOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var selenium = options is { Target: FilmTarget.Web, Driver: BrowserDriver.Selenium };
        var test = selenium ? "SeleniumStoryTest" : "PlaywrightStoryTest";
        var browserOptions = selenium ? "SeleniumOptions" : "PlaywrightOptions";
        var (usings, note, attribute) = options.Target == FilmTarget.Desktop
            ? StoryParts(options.Framework, "Cueline.Desktop", "DesktopStoryTest")
            : StoryParts(options.Framework, selenium ? "Cueline.Selenium" : "Cueline.Playwright", test);

        var languages = options.Languages;
        var body = options.Target switch
        {
            FilmTarget.Web => $$"""
                public sealed class HowToGetStarted : {{test}}
                {
                    private StartPage Start => new(Stage);

                    // No address here: the story begins at "url" in cueline.json. Override Options and set
                    // Url only for a story that begins somewhere else.

                    /// <summary>
                    /// Read once <b>without a browser</b> before anything is recorded, so the speech can be
                    /// made first and the picture can wait for it. Everything that touches the page
                    /// therefore belongs inside an action lambda — never outside one.
                    /// </summary>
                    protected override IEnumerable<Step> Story() =>
                    [
                        Step.Still(){{Say("Chapter", languages, "chapter")}}{{Say("Cue", languages, "page")}},

                        Step.Do(() => Start.ExpectReadyAsync()){{Say("Cue", languages, "each-step")}},
                    ];
                }

                """,

            _ => $$"""
                public sealed class HowToGetStarted : DesktopStoryTest
                {
                {{DesktopOptionsFor(options)}}

                    /// <summary>
                    /// Read once <b>without the application</b> before anything is recorded, so the speech
                    /// can be made first. Everything that touches the window belongs inside an action
                    /// lambda: Step.Do(() => new MainWindow(Stage).SaveAsync()).
                    /// </summary>
                    protected override IEnumerable<Step> Story() =>
                    [
                        Step.Still(){{Say("Chapter", languages, "chapter")}}{{Say("Cue", languages, "application")}},
                    ];
                }

                """,
        };

        var pages = options.Target == FilmTarget.Desktop ? string.Empty : "using __NAME__.Pages;\n";
        var desktop = options.Target == FilmTarget.Desktop
            ? "/// <para>\n/// A desktop story: it plays on Windows, where the application is started, its window\n/// placed and filmed, and every control found through UI Automation.\n/// </para>\n"
            : string.Empty;

        return "using Cueline;\n" + (options.Target == FilmTarget.Desktop ? string.Empty : selenium ? "using Cueline.Selenium;\n" : "using Cueline.Playwright;\n") + usings + (pages.Length > 0 ? "\n" + pages : string.Empty) + "\nnamespace __NAME__.Stories;\n\n" +
            "/// <summary>\n" +
            "/// A whole story: the steps, and what is said over each of them.\n" +
            "/// <para>\n" +
            "/// There is no identifier here and no title. <c>how-to-get-started</c> comes from the class\n" +
            "/// name, and the film's title in each language comes from its first chapter.\n" +
            "/// </para>\n" +
            desktop + note + "/// </summary>\n" + attribute + body;
    }

    /// <summary>The page file, named and written for the target chosen.</summary>
    public static (string File, string Content)? PageFor(InitOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        return options switch
        {
            { Target: FilmTarget.Web, Driver: BrowserDriver.Selenium } => (Path.Combine("Pages", "StartPage.cs"), SeleniumStartPage),
            { Target: FilmTarget.Web } => (Path.Combine("Pages", "StartPage.cs"), StartPage),
            _ => (Path.Combine("Pages", "MainWindow.cs"), MainWindow),
        };
    }

    /// <summary>
    /// The desktop story's options: the program given, or none yet — then the run says what to set
    /// rather than filming nothing.
    /// </summary>
    private static string DesktopOptionsFor(InitOptions options)
        => options.HasStart
            ? $$"""
                    /// <summary>
                    /// What is started, and filmed. When the program hands over to another process —
                    /// many do — name that one too: ProcessName = "MyApp".
                    /// </summary>
                    protected override DesktopOptions Options => new() { Launch = {{Literal(InitOptions.CleanStart(options.Start)!)}} };
                """
            : """
                    /// <summary>
                    /// What is started, and filmed: set Launch to your application — a name on the PATH or
                    /// a full path, Launch = @"C:\Tools\MyApp.exe". When the program hands over to another
                    /// process — many do — name that one too: ProcessName = "MyApp".
                    /// </summary>
                    protected override DesktopOptions Options => new();
                """;

    /// <summary>The page a start on your own site begins with: one check that it has loaded.</summary>
    public static string StartPage => """
        using Cueline;
        using Cueline.Playwright;

        namespace __NAME__.Pages;

        /// <summary>
        /// The first screen of your application, named in the words the product uses. A story says
        /// "add a customer"; it never says "find the element matching this selector".
        /// <para>
        /// Add a method for each thing a person does here — <c>SignInAsync</c>, <c>AddCustomerAsync</c> —
        /// with <c>ClickAsync</c>, <c>TypeAsync</c> and <c>ExpectVisibleAsync</c>, so the cursor travels
        /// to each control on camera.
        /// </para>
        /// </summary>
        public sealed class StartPage(IPlaywrightStage stage) : PlaywrightPageObject(stage)
        {
            /// <summary>Waits until the page has something on it.</summary>
            public Task ExpectReadyAsync() => ExpectVisibleAsync(Page.Locator("body"));
        }

        """;

    /// <summary>The page a start on your own site begins with, on Selenium WebDriver.</summary>
    public static string SeleniumStartPage => """
        using Cueline.Selenium;

        using OpenQA.Selenium;

        namespace __NAME__.Pages;

        /// <summary>
        /// The first screen of your application, named in the words the product uses. A story says
        /// "add a customer"; it never says "find the element matching this selector".
        /// <para>
        /// Add a method for each thing a person does here — <c>SignInAsync</c>, <c>AddCustomerAsync</c> —
        /// with <c>ClickAsync</c>, <c>TypeAsync</c> and <c>ExpectVisibleAsync</c>, each given a
        /// <see cref="By"/>, so the cursor travels to each control on camera.
        /// </para>
        /// </summary>
        public sealed class StartPage(ISeleniumStage stage) : SeleniumPageObject(stage)
        {
            /// <summary>Waits until the page has something on it.</summary>
            public Task ExpectReadyAsync() => ExpectVisibleAsync(By.TagName("body"));
        }

        """;

    /// <summary>The window a start on your own desktop application begins with.</summary>
    public static string MainWindow => """
        using Cueline.Desktop;

        namespace __NAME__.Pages;

        /// <summary>
        /// The main window of your application, named in the words the product uses.
        /// <para>
        /// Add a method for each thing a person does here, finding controls by their automation id —
        /// never by the words on them, which change with the language:
        /// </para>
        /// <code>
        /// public Task SaveAsync() => ClickAsync(ById("saveButton"));
        /// </code>
        /// <para>
        /// Accessibility Insights for Windows, or inspect.exe from the Windows SDK, shows each control's id.
        /// </para>
        /// </summary>
        public sealed class MainWindow(IDesktopStage stage) : DesktopObject(stage)
        {
        }

        """;
}
