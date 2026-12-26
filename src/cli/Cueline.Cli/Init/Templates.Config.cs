using System.Globalization;
using System.Text;

namespace Cueline.Cli;

internal static partial class Templates
{
    /// <summary>
    /// <c>cueline.json</c>, written out with a comment over every setting — what it does, and what
    /// else it could say — because the file is where people go to change things, and a setting nobody
    /// explains is a setting nobody dares touch.
    /// </summary>
    public static string ConfigFor(InitOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var text = new StringBuilder();
        var engines = options.Voices.Values.Select(v => v.Engine).Distinct(StringComparer.Ordinal).ToList();

        text.Append(CultureInfo.InvariantCulture, $$"""
            {
              // Lets Visual Studio and VS Code suggest every key and the values it takes, and explain
              // each one when you point at it. Cueline itself ignores it.
              "$schema": {{Json(ConfigSchema.Url)}},

              // Every language this project ships. A story saying something in a language absent from
              // here stops the run rather than quietly producing a film nobody asked for.
              "languages": [{{string.Join(", ", options.Languages.Select(Json))}}],


            """);

        text.Append(engines.All(e => e == "piper")
            ? """
                  // Who reads each language. Piper is free, offline and needs no account; one command
                  // downloads it with these voices, checked: cueline install piper

                """
            : $$"""
                  // Who reads each language: an engine and one of its voices, as `cueline voices` lists
                  // them. Built in: {{VoiceChoices.EngineNames("and")}}. Piper is free and offline;
                  // the others need an account and a key, which never goes in this file:

                """ + string.Concat(engines.Select(VoiceChoices.KeyNote).OfType<string>().Select(k => $"  //   {k}\n"))
                + "  // cueline doctor says whether each key is there; `cueline voices --sample <language>` lets you hear a voice.\n");

        text.Append("  \"voices\": {\n");
        text.Append(string.Join(
            ",\n",
            options.Languages.Select(l => $"    {Json(l)}: {{ \"engine\": {Json(options.Voices[l].Engine)}, \"voice\": {Json(options.Voices[l].Voice)} }}")));
        text.Append("\n  },\n\n");

        if (options.MarkAiNarration is { } marked)
        {
            text.Append(CultureInfo.InvariantCulture, $$"""
                  // Whether a film says, in its MP4 tags and its description, that its narration is
                  // AI-generated. Disclosure can be a legal duty, e.g. EU AI Act, article 50.
                  "markAiNarration": {{(marked ? "true" : "false")}},


                """);
        }

        if (options.Target == FilmTarget.Web)
        {
            text.Append(options.HasStart
                ? $$"""
                      // Where a story begins when it does not say so itself.
                      "url": {{Json(InitOptions.CleanStart(options.Start)!)}},


                    """
                : """
                      // Where a story begins when it does not say so itself: the address of your
                      // application. Uncomment it and set it before the first film.
                      // "url": "https://localhost:5001",


                    """);
        }

        if (options.TestCommand is { } command)
        {
            text.Append(CultureInfo.InvariantCulture, $$"""
                  // How the stories are played: cueline render runs this once for each part of a run
                  // (describe, measure, record) with CUELINE_* set. Only the story named in CUELINE_STORY
                  // registers a test, so the command needs no filter.
                  "test": { "command": {{Json(command)}} },


                """);
        }

        text.Append(CultureInfo.InvariantCulture, $$"""
              // The size of the picture, and therefore of the film. One number in one place: the
              // recording is captured at it and the film is cut to it.
              "capture": { "width": {{options.Width}}, "height": {{options.Height}} },

              // Where things live. Everything of Cueline's is in one folder, .cueline, beside this file;
              // finished films go to artifacts/films at the root of the repository. Uncomment a line
              // only to move something; paths are relative to this file, or absolute.
              //   {scripts} and {assets} name the two folders in an engine's "args" and in "look".

            """);

        text.Append(options.Films is null
            ? """
                  // "paths": {
                  //   "films":   "films",              // default: artifacts/films at the repository root
                  //   "cache":   ".cueline/cache",     // working files, spoken clips; never committed
                  //   "assets":  ".cueline/assets",    // boards, slides, logos the stories use
                  //   "scripts": ".cueline/scripts"    // helper scripts, e.g. a speech engine's wrapper
                  // },

                """
            : $$"""
                  "paths": {
                    "films": {{Json(options.Films)}}
                    // "cache":   ".cueline/cache",     // working files, spoken clips; never committed
                    // "assets":  ".cueline/assets",    // boards, slides, logos the stories use
                    // "scripts": ".cueline/scripts"    // helper scripts, e.g. a speech engine's wrapper
                  },

                """);

        var click = options.Click is null
            ? string.Empty
            : options.Click.Mark == "none"
                ? ",\n    \"click\": { \"mark\": \"none\" }"
                : $",\n    \"click\": {{ \"mark\": \"ripple\"{(options.Click.Color is null ? string.Empty : $", \"color\": {Json(options.Click.Color)}")}{(options.Click.Size is null ? string.Empty : $", \"size\": {options.Click.Size}")} }}";

        var look = click.Length == 0
            ? $"{{ \"highlight\": \"{options.Highlight.ToString().ToLowerInvariant()}\", \"scroll\": \"{options.Scroll.Name()}\" }}"
            : $"{{\n    \"highlight\": \"{options.Highlight.ToString().ToLowerInvariant()}\",\n    \"scroll\": \"{options.Scroll.Name()}\"{click}\n  }}";

        text.Append(CultureInfo.InvariantCulture, $$"""

              // How long the cache keeps a clip or a story's working files after they were last used.
              // 0 keeps everything for ever.
              "cache": { "retentionDays": {{options.RetentionDays}} },

              // How the thing a step is about to touch is shown:
              //   "dim"     - the rest of the screen darkens and the light glides to it
              //   "outline" - a red frame appears around it and fades; the smallest films
              //   "none"    - only the cursor
              // and when the page travels to it:
              //   "when-needed" - only when it is off screen (or covered); the picture stays still otherwise
              //   "center"      - always to the middle of the screen, even when it is already in view
              // "click" is the ring left where the pointer clicks: "ripple" or "none", with a "color".
              "look": {{look}}
            }

            """);

        return text.ToString();
    }
}
