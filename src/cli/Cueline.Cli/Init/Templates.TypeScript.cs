namespace Cueline.Cli;

/// <summary>
/// The story <c>cueline init</c> adds to a Playwright Test project: the same story the .NET scaffold
/// writes, in TypeScript on <c>@cueline/e2e</c>, saying the same sentences.
/// </summary>
internal static partial class Templates
{
    /// <summary>The story: one check on the project's own page, which begins at "url" in cueline.json.</summary>
    public static string TypeScriptStoryFor(InitOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var languages = options.Languages;
        var header = """
            import { expect, test } from '@playwright/test';
            import { story, Step } from '@cueline/e2e/playwright';

            """;
        var about = """
            /**
             * A whole story: the steps, and what is said over each of them.
             *
             * There is no identifier here and no title: how-to-get-started comes from the name, and the
             * film's title in each language comes from its first chapter. 'npx playwright test' plays it
             * as an ordinary test; 'cueline render how-to-get-started' films it.
             *
             * The function after the options is read once with no browser before anything is recorded, so
             * the speech can be made first and the picture can wait for it. Everything that touches the
             * page therefore belongs inside a step's action — never outside one.
             */

            """;

        return header + "\n" + about + $$"""
            // No address here: the story begins at "url" in cueline.json. Give the options a url only
            // for a story that begins somewhere else.
            story(test, 'HowToGetStarted', {}, stage => [
              Step.still(){{TsSay("chapter", languages, 4, "chapter")}}{{TsSay("cue", languages, 4, "page")}},

              Step.do(() => expect(stage.page.locator('body')).toBeVisible()){{TsSay("cue", languages, 4, "each-step")}},
            ]);

            """;
    }

    /// <summary><c>.chapter(…)</c> or <c>.cue(…)</c> once per language, under a TypeScript step.</summary>
    private static string TsSay(string method, IReadOnlyList<string> languages, int indent, params string[] keys)
        => Said(method, languages, keys, TsLiteral, indent);

    private static string TsLiteral(string text)
        => "'" + text.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("'", "\\'", StringComparison.Ordinal) + "'";
}
