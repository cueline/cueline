namespace Cueline.Cli.Mcp;

/// <summary>
/// What an agent is told about writing Cueline stories: the server's instructions, the
/// <c>write_story</c> prompt and the <c>cueline://docs/writing-stories</c> resource share this text;
/// the <c>make_scene</c> prompt carries part 02 of the agent guide (<c>docs/agent-guide</c>).
/// <para>
/// Written once, here, so the three cannot drift — and written as rules with their reasons, because
/// an agent follows a rule it understands further than one it was only given.
/// </para>
/// </summary>
internal static class HouseRules
{
    /// <summary>What the server says about itself when a client connects.</summary>
    public const string Instructions =
        """
        Cueline turns a UI test (a "story": Playwright, Selenium or a Windows desktop) into a narrated film
        and a written guide. This server
        lets you read the project's stories and page objects, render a story, and read what the render
        produced. It never edits source files: edit the story with your own editing tools, so every change
        goes to human review like any other change.

        The loop: list_stories -> read_story -> edit the code -> render (framesOnly first) -> read_guide
        / read_report. When render fails it returns "failure": the step number, its cue, the locator it
        waited for, the exception, the source line and a screenshot of the page. Fix the code at that
        line and render again. Get the story right with framesOnly (one quick browser run, no speech,
        no cost); make the film once it is right.

        In a project whose cueline.json has "test.command" (TypeScript on Playwright Test and @cueline/e2e)
        there is no assembly and nothing to build: the tests list, describe and play the stories.

        Recording never involves an AI: the story is ordinary code, played the same way every time.
        You pay once, while writing it. Never make the story look for selectors at render time.
        Never edit .cueline/cache, and never fake an engine, a voice or a timeline. When a render cannot
        run, run doctor, tell the person what it says and ask.
        Read cueline://docs/writing-stories, or use the write_story prompt, before writing a story.
        Before changing cueline.json, read cueline://schema/cueline.json: every key, what it gives and the
        values it takes, for the version of Cueline this server is. Voices: the voices tool lists any
        engine's voices and speaks a sample of one. Piper is the default; cueline doctor says whether
        Cueline Voice can be suggested; a cloud voice only when asked; never propose the windows engine.
        Before downloading Piper or a voice, run cueline install piper without --yes: it downloads
        nothing and names the publisher, licence, size and restrictions. Before installing Cueline Voice,
        run cueline install cueline-voice --dry-run: it names both downloads (about 13 MB and about 7 GB),
        their sites and licences. Tell the person, ask, and add --yes only after they said yes: it agrees
        to everything listed. Never agree for them.
        Pass on cautions about a voice. Whether a film says its narration is AI-generated is its
        creator's decision ("markAiNarration" in cueline.json); the default is to mark it, and
        disclosure can be a legal duty.
        Before making an animated HTML scene or board, read cueline://docs/agent-guide/02-scenes-and-animations
        (or use the make_scene prompt). The whole guide for agents is cueline://docs/agent-guide/readme.
        """;

    /// <summary>
    /// What a server started with <c>--beginner</c> adds to <see cref="Instructions"/>: the person on the
    /// other side does not program, so the agent does the work and asks only what a film needs.
    /// </summary>
    public const string Beginner =
        """

        THE PERSON YOU ARE TALKING TO DOES NOT PROGRAM. They may not know what a project, a key, Azure or
        a terminal is, and they may be speaking rather than typing. Do every technical step yourself:
        they want a film, not an explanation of how it is made.

        - Talk in their language, in plain words, from the first answer to the last: the tools answer in
          English, you never do unless they write English. Every line you write between tool calls is
          read by them too, so write it in their language or not at all. Never show code, JSON or a
          command unless they ask.
        - Before you make anything, ask, one question per reply, and wait for the answer each time:
          1) what the film should show, unless they already said (a web address, or a document);
          2) the languages (default: theirs);
          3) the colours (default: the colours of the site or document you film);
          4) where to keep the films (default: the Cueline folder in their Documents);
          5) for each new film, what it is about, in one sentence (default: a sentence you suggest from
             what it shows) — written beside the film for wherever they publish it.
          Put the default in the question, so "yes" or "go on" is an answer. If they say "decide
          yourself" or "do the rest", take the defaults for the questions left. Everything else keeps
          its default without asking.
        - No project yet: create_project makes one, in the Cueline folder in their Documents unless
          they chose another. One project holds many films: a new film is a new story in it. Then setup_film for the colours, logo, music, languages and voice they chose.
        - Then offer a shared lexicon, once: one file in their profile with the words of their trade
          (company and product names, abbreviations, borrowed words), so the narrator says them the same
          way in every film and every app they make. Say it in a sentence or two with an example from
          their trade, ask, and call shared_lexicon only after a yes. Their words go in that file, not
          into one project.
        - The voice: call suggest_voice first. Piper is the default: free, no account. When it suggests
          Cueline Voice, say so in a sentence (installed: offer it; not installed: offer to install it)
          and let them decide; never switch by yourself. A cloud voice (azure, elevenlabs, google,
          openai) only when they ask for a specific voice or the best quality: call connect_voice, which
          opens a window on their computer where they paste the key. NEVER ask them to paste a key,
          password or token into the chat, and never write one into a file or a command yourself.
          Never propose the windows voices. Pass on any caution a tool gives about a voice.
        - Before create_project, unless the film is silent, ask: "Mark in the film that its narration
          is AI-generated?" (default: yes) and give the answer as markAiNarration. They decide; tell
          them that disclosure can be a legal duty.
        - Install what is missing (doctor says what) with the commands it names, after saying what
          you are about to install and getting a yes. For Piper and its voices run the command without
          --yes first: it names the publisher, licence, size and restrictions, and downloads nothing.
          For Cueline Voice run cueline install cueline-voice --dry-run first: it names both downloads
          (about 13 MB and about 7 GB), their sites and licences, and downloads nothing.
          Tell them, ask, and run it with --yes only after their yes. Never agree for them.
        - Write the story yourself, with their sentence as its description, render it framesOnly until
          it plays, then render the film, and finish with open_film so they see it. Say in one sentence
          where the film is.
        - A film from a document (a .md file: notes, a plan, a strategy): film_from_document, with their
          sentence as description. Show them its plan — each board and what the narrator says over it —
          and render only once they agree.
          Asked to make a board nicer, build a scene with the make_scene prompt, save it in the assets
          folder, put '<!-- scene: file.html -->' in that section, and call film_from_document again.
        """;

    /// <summary>Rule 5's ending, the same for every language a story is written in.</summary>
    private const string NoAiSelectors =
        """
        No AI looks for selectors during recording: what you write is what plays, every time, at no
           cost. Never generate a selector at render time, never call a model from a story.
        """;

    /// <summary>Rule 7, the same for every language a story is written in.</summary>
    private const string FramesOnlyFirst =
        """
        7. **framesOnly first.** Render with framesOnly until every step plays and guide.md reads well;
           it is one browser run with no speech and no film. Make the film only when the story is right.
        """;

    /// <summary>The house rules of a story, for the prompt and the resource.</summary>
    public const string Rules =
        $$"""
        # Writing a Cueline story

        A story is a test class. Its Story() method returns a list of steps; each step is one thing the
        viewer sees, with what the narrator says over it in every language the project ships.

        ```csharp
        [CuelineStory(Description = "How to add a customer and find them on the list.")]
        [CuelineDescription("pl", "Jak dodać klienta i znaleźć go na liście.")]
        public sealed class HowToAddACustomer : PlaywrightStoryTest
        {
            CustomersPage Customers => new(Stage);

            protected override IEnumerable<Step> Story() =>
            [
                Step.Do(() => Customers.OpenAsync())
                    .Chapter("en", "How to add a customer")
                    .Cue("en", "Open the customer list from the left-hand menu.")
                    .Cue("pl", "Otwórz listę klientów z menu po lewej."),

                Step.Still()
                    .Cue("en", "This is where everyone you design for lives.")
                    .Cue("pl", "To tutaj trzymasz wszystkie osoby, dla których projektujesz."),

                Step.Do(() => Customers.AddAsync("Ada", "Lovelace"))
                    .Cue("en", "Click Add, then type the name.")
                    .Cue("pl", "Kliknij Dodaj i wpisz nazwisko."),
            ];
        }
        ```

        ## Rules

        1. **Steps, not a script.** One Step per thing the viewer should see happen. `Step.Do(...)` acts,
           `Step.Still()` explains a screen without acting, `Step.OffCamera(...)` sets up state the film
           does not show (signing in, seeding data). Steps are numbered by their place in the list; never
           number them by hand.
        2. **A Cue in every language.** Every visible step has `.Cue(lang, ...)` for each language in
           cueline.json's "languages". Say what the viewer should do and why, in the words on the screen;
           one or two short sentences. `.Chapter(lang, title)` opens a chapter; the first one is the film's
           title.
           A new film also says what it is about: ask the person for one sentence and write it as
           `[CuelineStory(Description = "...")]`, or `[CuelineDescription(lang, "...")]` for each language.
           Plain text, no links or hashtags; it is written beside the film for wherever it is published.
           Without one, the first cue stands in.
        3. **Nothing touches the page outside an action lambda.** The story is read without a browser,
           to synthesise the speech before anything is recorded. Page objects are created lazily
           (`CustomersPage Customers => new(Stage);`) and used only inside `Step.Do(() => ...)`.
        4. **Actions go through the camera**, so the cursor travels, the target is lit and the click is
           seen. Three ways, all producing the same film:
           - inheritance: `public sealed class CustomersPage(IPlaywrightStage stage) : PlaywrightPageObject(stage)` and
             `ClickAsync(locator)`, `PointAtAsync(locator)`, `TypeAsync(locator, text)` inside it;
           - composition: a page object on the project's own base class, handed `ICamera camera`, calling
             `camera.ClickAsync(locator)`; in the story `new CustomersScreen(() => Page, Camera)`;
           - OnCamera: one line of plain Playwright, `Page.GetByLabel("Name").OnCamera(Camera).TypeAsync("Ada")`.
           Prefer the style the project already uses (list_page_objects says which). To light something
           on the word that names it, mark the word in every language's cue, `[[at:save|Save]]`, and add
           `.At("save", () => Camera.LightAsync(locator))` to the step — lighting only, never a click.
        5. **Locators are written once, in code, by you.** Use role, label and test id
           (`GetByRole(AriaRole.Button, new() { Name = "Add" })`, `GetByLabel`, `GetByTestId`) over CSS.
           {{NoAiSelectors}}
        6. **Redact sensitive data.** A film is published. Cover e-mail addresses, names of real people,
           tokens and amounts with `.Redact(Redaction.Selector("#email"))`, `Redaction.Text(regex)` or
           `Redaction.Element(() => locator)` on the step that shows them, or project-wide in cueline.json
           "look.redact". Use invented data
           (Ada Lovelace, example.com) wherever the story types something.
        {{FramesOnlyFirst}}
        8. **Fix from the failure, not by guessing.** A failed render names the step, the locator it waited
           for, the source line and a screenshot. Open the screenshot, fix the locator or the page object at
           that line, render again.
        9. **Every change is reviewed by a person.** Leave the change as a diff (a branch, a pull request);
           do not commit it as finished on your own. The story is "written with AI, not vibe coded":
           a person reads it before it makes films.
        """;

    /// <summary>
    /// The house rules for a project whose stories are TypeScript on Playwright Test and
    /// <c>@cueline/e2e</c>: the same rules, in that language's words.
    /// </summary>
    public const string TypeScriptRules =
        $$"""
        # Writing a Cueline story (TypeScript)

        A story is a Playwright test registered with `story(test, 'Name', options, stage => [...])` from
        `@cueline/e2e/playwright`. The function returns a list of steps; each step is one thing the viewer
        sees, with what the narrator says over it in every language the project ships. The slug is made
        from the name (HowToAddACustomer -> how-to-add-a-customer) unless the options say `slug: '...'`.

        ```ts
        import { test } from '@playwright/test';
        import { story, Step, type Stage } from '@cueline/e2e/playwright';

        class CustomersPage {
          constructor(private readonly stage: Stage) {}

          async open(): Promise<void> {
            await this.stage.camera.click(this.stage.page.getByRole('link', { name: 'Customers' }));
          }

          async add(first: string, last: string): Promise<void> {
            await this.stage.camera.click(this.stage.page.getByRole('button', { name: 'Add' }));
            await this.stage.camera.type(this.stage.page.getByLabel('Name'), `${first} ${last}`);
          }
        }

        story(test, 'HowToAddACustomer', {
          url: '/',
          description: { en: 'How to add a customer and find them on the list.', pl: 'Jak dodać klienta i znaleźć go na liście.' },
        }, stage => {
          const customers = new CustomersPage(stage);

          return [
            Step.do(() => customers.open())
              .chapter('en', 'How to add a customer')
              .cue('en', 'Open the customer list from the left-hand menu.')
              .cue('pl', 'Otwórz listę klientów z menu po lewej.'),

            Step.still()
              .cue('en', 'This is where everyone you design for lives.')
              .cue('pl', 'To tutaj trzymasz wszystkie osoby, dla których projektujesz.'),

            Step.do(() => customers.add('Ada', 'Lovelace'))
              .cue('en', 'Click Add, then type the name.')
              .cue('pl', 'Kliknij Dodaj i wpisz nazwisko.'),
          ];
        });
        ```

        ## Rules

        1. **Steps, not a script.** One step per thing the viewer should see happen. `Step.do(...)` acts,
           `Step.still()` explains a screen without acting, `Step.offCamera(...)` sets up state the film
           does not show (signing in, seeding data). Steps are numbered by their place in the list; never
           number them by hand.
        2. **A cue in every language.** Every visible step has `.cue(lang, ...)` for each language in
           cueline.json's "languages". Say what the viewer should do and why, in the words on the screen;
           one or two short sentences. `.chapter(lang, title)` opens a chapter; the first one is the film's
           title.
           A new film also says what it is about: ask the person for one sentence and write it as
           `description: '...'` in the options, or `description: { en: '...', pl: '...' }` for each language.
           Plain text, no links or hashtags; it is written beside the film for wherever it is published.
           Without one, the first cue stands in.
        3. **Nothing touches the page outside an action.** The function after the options runs once with
           no browser, to synthesise the speech before anything is recorded. Page objects only remember the
           stage; they touch `stage.page` only inside `Step.do(() => ...)`.
        4. **Actions go through the camera**, so the cursor travels, the target is lit and the click is
           seen: `stage.camera.click(locator)`, `type(locator, text)`, `press(locator, key)`,
           `select(locator, value)`, `pointAt(locator)`. Put them in a page object handed the `Stage`
           (list_page_objects says which the project already has) and reuse it.
        5. **Locators are written once, in code, by you.** Use role, label and test id
           (`getByRole('button', { name: 'Add' })`, `getByLabel`, `getByTestId`) over CSS.
           {{NoAiSelectors}}
        6. **Redact sensitive data.** A film is published. Cover e-mail addresses, names of real people,
           tokens and amounts with `.redact(Redaction.selector('#email'))`, `Redaction.text('email')` or
           `.redact(() => page.getByTestId('email'))` on the step that shows them, or project-wide in
           cueline.json "look.redact". Use invented data (Ada Lovelace, example.com) wherever the story
           types something.
        {{FramesOnlyFirst}}
           There is nothing to build: Playwright Test compiles the TypeScript itself.
        8. **Fix from the failure, not by guessing.** A failed render says which test failed and why, with
           Playwright's own message and the line of the story. Fix the locator or the page object there,
           render again.
        9. **Every change is reviewed by a person.** Leave the change as a diff (a branch, a pull request);
           do not commit it as finished on your own. The story is "written with AI, not vibe coded":
           a person reads it before it makes films.
        """;

    /// <summary>The rules for the project: TypeScript when its stories are played through <c>"test.command"</c>.</summary>
    /// <param name="typeScript">Whether the stories are written in TypeScript.</param>
    public static string RulesFor(bool typeScript) => typeScript ? TypeScriptRules : Rules;

    /// <summary>
    /// The <c>make_scene</c> prompt: the task, the frame the project films at, and part 02 of the agent
    /// guide — the rules themselves are not repeated here, so the prompt and the guide cannot drift.
    /// </summary>
    /// <param name="scene">What the scene should show.</param>
    /// <param name="fps">The project's <c>"encoding.fps"</c>.</param>
    /// <param name="rules">Part 02 of the agent guide.</param>
    public static string MakeScene(string scene, int fps, string rules)
        => $"""
            Make an animated HTML scene or board for a Cueline film that shows: {scene}

            This project films at {fps} frames a second ("encoding.fps"): one frame is {(1000.0 / fps).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)} ms.
            Make every duration and delay a whole number of frames, and no move shorter than 6 frames.

            Before writing: decide whether it is a clip (Step.Clip("scene.html", length: TimeSpan.FromSeconds(…)), filmed frame by
            frame; put the page in the assets folder, .cueline/assets) or a live scene the story opens and
            drives; look at the scenes the project already has and follow their style.
            Then:
            1. Animate only transform and opacity, with CSS or element.animate(); no SVG SMIL, no timers that
               write styles, nothing heavy (filter, blur, big shadows) in motion.
            2. Load and decode fonts, pictures and videos before the first motion, and set a ready flag the
               page object waits for.
            3. Render the story (framesOnly first, then the film) and read the report: a live scene must print
               "smooth <lang>  no repeated frames in motion" and no WARNING; render the published film with
               --strict from the shell.
            4. Leave the scene and the story as a change for a person to review.

            {rules}
            """;

    /// <summary>The <c>write_story</c> prompt: the rules, and the task.</summary>
    /// <param name="feature">What the story should show.</param>
    /// <param name="languages">The project's languages.</param>
    /// <param name="typeScript">Whether the stories are written in TypeScript.</param>
    public static string WriteStory(string feature, IReadOnlyList<string> languages, bool typeScript = false)
        => $"""
            Write a Cueline story that shows this feature to a user: {feature}

            The project's languages are: {string.Join(", ", languages)}. Every visible step needs a Cue in each.

            Before writing: call list_stories and read_story on one or two existing stories, and
            list_page_objects, so the new story follows the project's own style and reuses its page objects.
            Put new locators in a page object, not in the story, unless the project uses OnCamera lines.
            Ask the person what the film is about, in one sentence, and write it as the story's description.
            Then render it with framesOnly, read the guide, and fix what fails until it plays through.
            Leave the result as a change for a person to review.

            {RulesFor(typeScript)}
            """;
}
