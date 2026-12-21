# 01 – Writing stories

The house rules of a story are kept in one place, the tool itself, so this page does not repeat them
in other words. Read them before writing a story:

- over MCP: the resource `cueline://docs/writing-stories` (C# or TypeScript, whichever the project
  uses), or the prompt `write_story` with the feature to show;
- in the repository: `src/cli/Cueline.Cli/Mcp/HouseRules.cs`, and the [documentation](../README.md) for the
  whole API.

What follows is how to apply them, in the order an agent works.

## 1. Look before you write

Read one or two existing stories and the page objects the project has (`list_stories`,
`read_story`, `list_page_objects` over MCP; otherwise the `Stories/` and `Pages/` folders). Follow the
project's style — inheritance (`PlaywrightPageObject`), composition (`ICamera`) or one-line `OnCamera` — and
reuse its page objects. New locators go into a page object, by role, label or test id.

## 2. The shape of a story

- **One step per thing the viewer sees.** `Step.Do(...)` acts, `Step.Still()` explains a screen,
  `Step.OffCamera(...)` prepares what the film does not show, `Step.Clip("scene.html", length: TimeSpan.FromSeconds(4))`
  plays an HTML scene or a video full-frame (see [02](02-scenes-and-animations.md)),
  `Step.Agenda()` lists the chapters still to come.
- **A cue in every language** of `cueline.json` `"languages"`: `.Cue("en", …)`, `.Cue("pl", …)`. One
  or two short sentences in the words on the screen. A language missing from `"languages"` stops the
  run. `.Chapter(lang, title)` opens a chapter; the first is the film's title unless
  `[CuelineStory(Title = …)]` / `[CuelineTitle(lang, …)]` says otherwise.
- **A description for a new film.** Ask the person what the film is about, in one sentence, and write it
  as `[CuelineStory(Description = …)]` (or `[CuelineDescription(lang, …)]` per language; in TypeScript
  `{ description: … }`). Plain text, no links or hashtags. Without it, the first cue stands in.
- **Nothing touches the page outside an action.** The story is read without a browser first, to say
  the narration; page objects are created lazily (`CustomersPage Customers => new(Stage);`) and used
  only inside `Step.Do(() => …)`.
- **Actions go through the camera**, so the cursor travels and the click is seen. To light an element
  on the word that names it, mark the word in every language (`[[at:save|Save]]`) and add
  `.At("save", () => Camera.LightAsync(locator))` — lighting only, never a click.
- **Cue markup** for the narrator: `[[pause:300]]`, `[[em:…]]`, `[[spell:PDF]]`,
  `[[lang:en-US|Page Object]]`, `[[date:…]]`, `[[number:…]]`, `[[voice:role]]` and the rest are in
  the [Pronunciation](../narration.md#pronunciation) section of the documentation. Words the narrator gets wrong
  belong in the lexicon, not in the cue: [Pronunciation](../narration.md#pronunciation).

## 3. Redaction

A film is published. Cover e-mail addresses, real names, tokens and amounts on the step that shows
them — `.Redact(() => Profile.Email)`, `.Redact(Redaction.Selector("[data-secret]"))`,
`.Redact(Redaction.Text("token"))` — or for the whole project in `cueline.json` `"look.redact"`.
Type only invented data (Ada Lovelace, `example.com`). A render that was asked to cover something
and covered nothing says `WARNING: redaction …`: a selector no longer matches.

## 4. Frames-only first

```
cueline render <assembly> <slug> --frames-only
```

One browser run, no speech, no film, no cost: every step played and photographed, and the written
guide (`guide.md` and the step pictures) written. Repeat until every step plays and the guide reads
well. Only then make the film (without `--frames-only`), which says the narration — paid, for a cloud
voice — and records against it.

## 5. When a step fails

The render names the step, its cue, the locator it waited for, the exception, the project's source
lines and a screenshot; the same is written to `.cueline/cache/work/<slug>/failure.json` and
`failure.png`. Open the screenshot, fix the locator or the page object at that line, render again.
Do not guess, and never make the story search for a selector at render time.

## 6. Hand it over

Leave the story as a change for a person to review.
