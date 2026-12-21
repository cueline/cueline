# Insets, clips and the written guide

**An inset** is a small picture in a corner of the film, shown for as long as its step lasts — what
a setting looks like while the narration talks about it, the element a selector finds, a slide
beside the screen it explains. It is a modifier, like `.CloseUp()` or `.Hold()`:

```csharp
// A picture from the assets folder (a plain string; .mp4/.webm/.gif are looped as video).
Step.Still()
    .Cue("en", "With highlight set to dim, everything around the target goes dark.")
    .Inset("look-dim.png", InsetPosition.TopRight, size: 0.3, caption: "look.highlight: dim"),

// A picture of the living page, taken during the run, with the element boxed.
Step.Still()
    .Cue("en", "This is the search box the page object finds.")
    .Inset(InsetSource.Element(() => Atlas.SearchBox), InsetPosition.Right),

// A whole region — the search form — with one element inside it boxed.
.Inset(InsetSource.Element(() => Atlas.SearchForm, highlight: () => Atlas.SearchBox))

// The whole visible page of another tab, one element on it boxed.
.Inset(InsetSource.Screen(() => Docs.Page, highlight: () => Docs.Example))

// Anything else that can make a PNG: a desktop window, a chart drawn in code.
.Inset(InsetSource.Capture(async () => InsetPicture.FromPng(await TakeAsync())))
```

On Selenium the same two `InsetSource.Element(…)` take a `By` (or an `IWebElement`) in place of the
locator — `InsetSource.Element(() => Atlas.SearchForm, highlight: () => Atlas.SearchBox)` with
`By` properties — and make the same picture: the element with room round it, the box drawn at the cut.

A desktop story (`Cueline.Desktop`) has the same two, taking a UI Automation element —
`InsetSource.Element(() => Window.Totals)` and
`InsetSource.Element(() => Window.Toolbar, highlight: () => Window.SaveButton)` — photographed
from the screen with the covers on, inside the recorded picture: the window slides at the picture's
edge as it does at the page's, and a control outside the picture is refused rather than scrolled to.

A bare file name is looked for in the assets folder (`paths.assets`, `.cueline/assets`); `{assets}/…`,
`{root}/…` and absolute paths mean what they say. The inset is laid on when the film is cut — the
recording is untouched — with a thin border and a soft shadow, fading in as its step begins and out
just after it ends. The box round a captured element is drawn by ffmpeg, never on the page, so it is
not filmed. The caption is a line under the picture, photographed by the browser like the title card;
it is not translated, so keep it to what is the same in every language (a setting, a file, a selector)
and say the rest in the narration. One inset per step; positions are `TopRight` (default), `TopLeft`,
`BottomRight`, `BottomLeft`, and `Left` / `Right` for a panel down that side.

Every inset's look is the project's:

| Key | Default | What it is |
|---|---|---|
| `look.inset.position` | `top-right` | where an inset goes when its step does not say: `top-right`, `top-left`, `bottom-right`, `bottom-left`, `left`, `right` |
| `look.inset.size` | `0.3` | width as a share of the film's, when its step does not say (0.05–0.9) |
| `look.inset.marginPx` | `32` | distance from the edges of the film |
| `look.inset.border` / `borderPx` | `#ffffff` (the brand's `surface` when declared) / `4` | the frame round the picture (and the caption's card); `0` for none |
| `look.inset.shadow` | `true` | a soft shadow behind it |
| `look.inset.fadeMs` | `250` | fade in and out; `0` cuts straight in |
| `look.inset.highlightColor` / `highlightPx` | `#f43f5e` / `4` | the box round a captured element |
| `look.inset.outline` / `outlinePx` | `#d0d7de` / `1` | a thin darker line round the frame, so a white frame shows on a white page; `0` for none |
| `look.inset.dim` | `0.2` | how much a captured picture is darkened round the boxed element (0–1) |

**A clip** is a step that plays a video full-frame in place of the screen, with its narration over it:

```csharp
Step.Clip("intro.html", length: TimeSpan.FromSeconds(4))            // an HTML/CSS animation, filmed frame by frame
    .Chapter("en", "Pointing things out")
    .Cue("en", "This opening is an animation an assistant wrote."),

Step.Clip("{assets}/how-it-works.mp4"),         // or a video: mp4, webm, mov, gif

Step.Clip("{root}/artifacts/films/tutorial-{lang}.mp4", sound: true),  // another film, heard, in each language
```

It takes a step number and is narrated like `Step.Still()`, and lasts as long as the longer of the
clip and its sentence — a short clip holds its last frame, a long one plays out. Its own sound is
left out, unless `sound: true` asks for it: then the clip is heard where it plays, the music goes down
under it as it does under the narrator, and a clip step with no `Cue` simply lets the clip speak — the
way one film plays another, finished film in full. `{lang}` in the name is the language being cut, so a
film made in every language plays the version of the same language — a video, or a page with its text in that
language (`board-{lang}.html`), filmed once per language. Only a video can be heard; a page is filmed
without sound and `sound: true` on one is refused. **An assistant can make the animation:** ask for "a four-second HTML page with a CSS
animation of …", save it as `.cueline/assets/intro.html` and name it in `Step.Clip`. Cueline opens
it in Chromium, pauses every CSS animation and moves it to the moment of each frame, advances the
page's clock (timers, `requestAnimationFrame`) one frame at a time, and joins the frames into a
video — so the same page makes the same clip on any machine. A board or a slide is the same thing:
an HTML page in the assets folder, a clip in the story (an agenda needs no page: see `Step.Agenda()` below). The Atlas example's
`ReadingAnEntry` opens on a clip and shows a captured inset.

**An agenda** is a slate of the chapters still to come — "What we will see" — with how long each
lasts, computed by Cueline. No page to write and no second render to learn the lengths:

```csharp
Step.Clip("intro.html", length: TimeSpan.FromSeconds(4))
    .Chapter("en", "Introduction"),

Step.Agenda()                                   // lists every chapter after it, with its length
    .Cue("en", "Here is what this film covers."),

Step.Do(() => Terminal.InstallAsync())
    .Chapter("en", "Installation")
    .Cue("en", "First, the tool."),
```

The lengths come from the film's plan: once the narration is measured and the recording made, the
plan knows where every chapter starts, so the slate is drawn then — after planning, before the one
encode — and spliced in where its step stands, like a clip. Its own length is known before planning
(`Step.Agenda(length: TimeSpan.FromSeconds(5))`, else `look.agenda.seconds`, stretched to its narration), so drawing it
late moves nothing. Every title sits on one line, in one column as wide as the longest title in that
language; a list too wide for the frame is made smaller instead of wrapped.

**An end slate** closes every film when the project asks for one — "Made with Cueline", the film's
title and the story it was made from:

| Key | Default | What it is |
|---|---|---|
| `look.agenda.seconds` | `6` | how long an agenda stays up when its step does not say; narration keeps it up longer |
| `look.agenda.page` | Cueline's | your own HTML: `{heading}`, `{items}`, `{title}`, `{language}` |
| `look.agenda.heading` | "What we will see" / "Co zobaczymy" | the heading per language; other languages fall back to English |
| `look.outro` | none | the end slate; `null` or `"seconds": 0` for none |
| `look.outro.seconds` | `3` | how long it stays up |
| `look.outro.text` | "Made with Cueline" / "Zrobione w Cueline" | its line per language; `{title}` and `{slug}` are replaced |
| `look.outro.page` | Cueline's | your own HTML: `{text}`, `{title}`, `{slug}`, `{language}` |

**Before and after the film** the two ends mirror each other: a video of your own (a channel's ident,
a sign-off), then the title card — the film — then the end slate, then another video of your own.

```
[opening video] → [opening card] → film → [closing card] → [closing video]
```

```json
"look": {
  "opening": { "video": "{assets}/ident.mp4", "card": { "seconds": 2.5 } },
  "closing": { "card": { "seconds": 3 }, "video": "{assets}/sign-off.mp4" }
}
```

| Key | Default | What it is |
|---|---|---|
| `look.opening.video` | none | a video played first; any format ffmpeg reads, a bare name looked for in the assets folder |
| `look.opening.card` | `look.bumper` | the title card, as `look.bumper` describes it (`seconds`, `page` with `{title}`, `{language}`, `show`, `text`) |
| `look.closing.card` | `look.outro` | the end slate, as `look.outro` describes it (`seconds`, `page`, `text`, `show`) |
| `look.closing.video` | none | a video played last |

A video is encoded with the film, in the same pass: fitted to the film's size (the rest padded, never
stretched), at its rate and pixel shape, and its sound resampled and laid where it plays — a video
without sound plays over silence, and music under the film goes down under a video's sound as it does
under the narrator. Its length is measured before the film is planned, so the subtitles (`.vtt` and
`.srt`), the chapters in the film and in `.chapters.txt`, an agenda, insets, `look.poster.at`, the
clapperboard check and the length "What's new" leaves off the end are all moments of the finished
film, both videos included. `look.bumper` and `look.outro` keep working as the older names of the two
cards; `opening.card` and `closing.card` win when both are written. Each of the four can be switched
off on its own with `null` — `"opening": { "card": null }` takes the card away even from a project that
still writes `look.bumper` — and `"opening": null` or `"closing": null` switches a whole end off.

## The brand: one source of style

`"brand"` is the project's face, written once, and everything Cueline draws takes its style from it:
the title card, the end slate, the agenda, the mark in the corner, `guide.html` and the index of films.

```json
"brand": {
  "name": "Acme",
  "logo": "assets/brand/logo.png",
  "colors": { "background": "#020617", "surface": "#0f172a", "text": "#f1ece4", "muted": "#94a3b8", "accent": "#bf8f58" },
  "fonts": { "heading": "Libre Baskerville", "body": "Inter" },
  "css": "assets/brand/cueline.css"
}
```

| Key | Cueline's own | What it is |
|---|---|---|
| `brand.name` | none | the product's name; the logo's alternative text |
| `brand.logo` | the clapperboard | a picture any browser shows, relative to the project or with `{assets}` |
| `brand.colors.background` | `#14161b` | behind everything |
| `brand.colors.surface` | `#2a2e37` | panels, the agenda's rules, the end slate's story box |
| `brand.colors.text` | `#f4f5f7` | text |
| `brand.colors.muted` | `#9aa1ad` | text that says less: an agenda's lengths, the film's title under the end slate's line |
| `brand.colors.accent` | `#6f9bff` | what stands out: the bar under a title, an agenda's numbers |
| `brand.fonts.heading` / `body` | Segoe UI, then the system's | a family's name, as the font calls itself |
| `brand.css` | none | a style sheet of your own, put in after Cueline's so it can change anything |

A role left out is Cueline's own; a project without `"brand"` gets Cueline's own look.

**One style sheet for every page.** Each page Cueline draws gets Cueline's `brand.css` in its head:
the roles as CSS variables — `--cueline-background`, `--cueline-surface`, `--cueline-text`,
`--cueline-muted`, `--cueline-accent`, `--cueline-font-heading`, `--cueline-font-body`,
`--cueline-logo` (a `url()`) — and a class on its body: `cueline-card`, `cueline-agenda`,
`cueline-guide`, `cueline-watermark`, `cueline-index`. Your `brand.css` is linked last, so
`body.cueline-card h1 { letter-spacing: 0 }` is all it takes to change one thing. A page of your own
(`"page"`) gets the same sheet, so it can use `var(--cueline-accent)` and stay in step with the brand.
The guide and the mark in the corner take only the roles you declare: the guide is a page for reading,
light or dark as the reader likes it, and keeps that until you say otherwise.

**Cards Cueline composes.** A title card or an end slate switched on without `"page"` is drawn by
Cueline. Once the project declares a `"brand"`, or the card says what it `"show"`s, it is composed from
the brand and these fields, in the order written:

| Field | What it shows |
|---|---|
| `logo` | the brand's logo, or Cueline's clapperboard when it has none |
| `number` | the story's number in its line: its `Order`, two digits at least |
| `title` | the film's title, in the language being cut |
| `line` | the name of the story's line |
| `text` | the card's own text, per language; `{title}` and `{slug}` are replaced in it |

```json
"look": {
  "opening": { "card": { "show": ["logo", "title"] } },
  "closing": { "card": { "show": ["logo", "text"], "text": { "pl": "acme.pl", "en": "acme.com" } } }
}
```

The title card shows the logo and the title when it does not say, the end slate the logo and its line
(`text`, "Made with Cueline" unless you say otherwise). A field with nothing to say — no number, no line,
no text in that language, else the English one — is left out rather than drawn empty. `show` and `text`
are read when the film is cut, so a variant or a line can change them. With `"page"` your page is used
instead, and `{number}`, `{line}`, `{text}` and `{slug}` are replaced in it as well as `{title}`. The
agenda keeps cutting the film as it always has (`Step.Agenda()`) and takes its look from the brand
unless `look.agenda.page` is given.

**The marks on the recording** take the colours you declare: the click ring, the frame of the
`"outline"` highlight and the box round what an inset points at take `accent`, an inset's frame and caption card `surface`, the frame's thin outline
`muted`, and the block that covers data the darker of `background` and `text` — so a cover still reads
as one on a light brand. A colour written in `"look"` (`look.click.color`, `look.inset.border`,
`look.redact.color`…) always wins. A role you do not declare leaves its mark as it always was: one
accent cannot be both of today's reds, so nothing is guessed. The clapperboard Cueline holds up at the
start of each take is a signal for the cut, never in the brand's colours.

The brand's fonts are what the cards are set in. `cueline doctor` says when `brand.fonts` names one
that `requires.fonts` does not, so the machine is checked for it before a card comes out in a fallback
face; nothing is added for you.

## Encoding: how the film is written out

`"encoding"` in `cueline.json` says how the finished film is encoded. The defaults are libx264 at
`"crf": 16` and `"preset": "slow"`, and with libx264 the cut adds `-x264-params aq-mode=3`, which keeps
the dark gradients of boards and title cards from banding — unless `"args"` tune x264 themselves
(`-x264-params`, `-x264opts`, `-aq-mode`). A hardware encoder has no `-crf`: point `"codec"` at
`h264_nvenc`, set `"crf": null` and say what it needs in `"args"`:

```json
"encoding": { "codec": "h264_nvenc", "preset": null, "crf": null, "args": ["-cq", "20", "-rc", "vbr"] }
```

The recording the cut starts from is lossless in a browser: Playwright and Selenium films are both
recorded from Chromium's own screencast, frame by frame at the page's size, by ffmpeg (libx264 crf 0,
4:4:4, Matroska), so the cut's encode is the only one the picture goes through. Without ffmpeg a
Playwright take falls back to Playwright's own recorder (low-bitrate VP8) and says so.

## Variants: other cuts of the same recording

One recording, several films: a version without the ident for the help centre, a shorter end for
social media. A variant names only what differs from `cueline.json`, and only what the cut reads —
`look.opening`, `look.closing`, `look.bumper`, `look.outro`, `look.watermark`, `look.agenda`,
`look.poster`, `look.inset`, `look.music`, `encoding`, `guide`, `subtitles`, `paths.films`,
`paths.film`. Objects merge key by key, a value replaces, and `null` switches a setting off:

```json
"variants": {
  "help-centre": { "look": { "opening": { "video": null }, "closing": { "video": null } } },
  "social": { "look": { "opening": null, "watermark": null }, "encoding": { "formats": ["vertical"] } }
}
```

```
cueline render Docs.dll invoice --variant help-centre
cueline cut    Docs.dll invoice --variant help-centre
```

- **Only the variant is made.** `render --variant` cuts the variant from the recording there is and
  leaves the film itself as it was; it says the story and records it only when there is no recording
  yet (and then still makes only the variant — run `render` without `--variant` for the film).
- **Beside the film, under its own name**: `<film>-<variant>.mp4`, with its own `.vtt`, `.srt`,
  `.chapters.txt`, `.description.txt`, poster and versions (`<film>-<variant>.vertical.mp4`). Cutting
  a variant again replaces every file of its own (`<film>-<variant>.*`, in whatever formats it was cut before), and
  cutting the film again keeps its variants; only a film cut under an old number goes with its
  variants. A variant writes no guide: the guide is the story's, made with the film.
- **Checked before anything runs.** An unknown variant, or one that changes something read while
  recording (`look.highlight`, `capture`, the voices, …), stops the command and names the key — a
  variant is cut from the same recording, so it cannot change what is in it. Put such a key in a line
  or in the story's `[CuelineSetting]` instead. A variant's name is part of a file name, so it takes no
  spaces, no `.` and none of `/ \ : * ? " < > |`.
- The watermark's `notice` is per language already, so "draft" or "internal" in one variant and nothing
  in another needs nothing new: `"watermark": { "notice": { "en": "Internal" } }` in the variant.

**Music under the narration** goes down while the narrator speaks and comes back in the pauses:

```json
"look": { "music": { "file": "theme.mp3", "volume": 0.25, "duckTo": 0.06, "fadeMs": 400 } }
```

Not by ear. The plan already knows when every sentence starts and ends, so the music's loudness is
written down as a function of time before ffmpeg starts — down over `fadeMs` before the first word,
back over `fadeMs` after the last — and the same film ducks the same way every time. A breath between
paragraphs (a pause shorter than two fades and a second) keeps it down rather than letting it pump.
The track is looped when it is shorter than the film, fades in at the start and away over the last two
seconds. Narration and music together go through a limiter at -0.5 dBFS, so a loud word over the
music never clips. `volume` and `duckTo` are shares of the track's own loudness (0–1); a bare file name is looked
for in the assets folder.

**A "What's new" film** for the release notes is made from what is already there. Mark what a
release brings — a whole story, or one new chapter in an older one:

```csharp
[CuelineStory(Since = "2.4")]                     // the whole story is new in 2.4
public class AddingMusic : PlaywrightStoryTest { ... }

Step.Do(() => Editor.OpenAgendaAsync())
    .Chapter("en", "An agenda that counts itself")
    .Since("2.4"),                                // this chapter is new in 2.4
```

```
cueline whats-new bin/Debug/net10.0/Tutorials.dll 2.4 [--lang en] [--render]
cueline whats-new 2.4 [--lang en] [--render]        # a project played through "test.command"
```

In TypeScript the marks are `{ since: '2.4' }` in a story's options and `.since('2.4')` on a step; with
no assembly the tests list the stories and describe each, and the film is made the same way.

It writes `artifacts/films/whats-new-2-4/<language>/whats-new-2-4-<language>.mp4`: an agenda slate
headed "What's new in 2.4" listing every part with its length, then each part cut out of its story's
finished film — a whole story without its end slate, a chapter as the stretch that chapter covers —
and the project's end slate, if it has one. Subtitles, chapters inside the file and
`.chapters.txt` come along. The parts are in catalogue order (`Order`, then slug); a story not told in a language is left out of
that language's film. A whole story's end slate is left out by the length written into its film when
it was cut. A new chapter that is a story's first starts at the film's start, title card included. The story films
have to exist; `--render` renders the marked stories first. `look.agenda.whatsNew` sets the heading
per language (`{version}` is the release). The step marked has to open a chapter — that is what the
film is cut at — and a story that says so is refused when it is read.

**The written guide** is made beside every film from the finished film: `guide.md`, and the same page
as `guide.html` — one self-contained file with its styling inside it, light or dark as the reader's
browser is, every step's words, the screen it happens on and the clicked control cropped from that
screen, all named relative to the page so the folder can be copied anywhere. `"guide": { "html": false }`
in `cueline.json` writes only `guide.md`.

`guide.html` has a search box at the top: it narrows the page to the steps holding every word typed,
ignoring case and accents, with nothing loaded from anywhere. Every step carries an anchor that stays
put across renders and languages — `<slug>-step-<n>`, from the story's own step number, or a name of
your own:

```csharp
Step.Do(() => Reports.ExportAsync())
    .Cue("en", "Export the report as CSV.")
    .Anchor("export-csv"),          // guide.html#monthly-report-export-csv
```

A "?" button in the application links to `guide.html#monthly-report-export-csv`, and keeps working
when steps are added before it.

**Your own material after the steps.** Every render writes the guide's folder anew, so nothing typed
into `guide.md` or `guide.html` by hand survives. Keep it instead in a Markdown file of its own,
committed with the stories, and Cueline adds it to the end of `guide.md`, `guide.html` and every export
on each render:

```
.cueline/assets/guides/monthly-report.pl.md   for the Polish guide only
.cueline/assets/guides/monthly-report.md      for every language without a file of its own
```

The folder follows `paths.assets`. In `guide.html` headings, paragraphs, lists, code blocks, bold,
italics, inline code, links and pictures become markup; anything else, raw HTML included, is shown
as text. Name pictures by a full address, or relative to the film's folder.

**The guide without a film.** `--frames-only` plays the story once — in the browser, or on the desktop
for a desktop story — photographs each step as it settles and writes the guide from those pictures —
no narration, no recording, no ffmpeg, no speech engine. A desktop story is drawn as for a film (covers,
backdrop, light, click ring) with the frame guard watching, and leaves the same `stills.json` and
`stills/`; a window of another program over the picture stops it and deletes its pictures. Quick enough to refresh the documentation in CI on every commit:

```
cueline render tests/bin/Release/net10.0/App.Tests.dll monthly-report --frames-only --export mkdocs
```

**Exports for documentation sites.** `--export mkdocs`, `docusaurus` or `docfx` (a list, or the option
repeated; on `render` and on `cut`) writes `guide.<site>.md` beside `guide.md`, with the site's front
matter and note, pictures relative to the page and the same anchor before every step:

```markdown
---
title: "Monthly report"
---

# Monthly report

!!! note
    Written by Cueline from the story `monthly-report`. Changes made here are replaced by the next render.

<a id="monthly-report-export-csv"></a>

**3.** Export the report as CSV.

![Export the report as CSV.](frames/step-03.png)
```

Copy the page and its `frames` folder into the site together — `docs/guides/<slug>/index.md` and
`docs/guides/<slug>/frames/`. Chapters keep the heading ids the site gives them.
