# Configuration: cueline.json and its folders

## Marking AI narration

`"markAiNarration"` says whether a film states, in its MP4 tags and its description, that its narration is
AI-generated. `cueline init` asks when it sets up a project (`--yes` and flags leave it out); left out, the
narration is marked. Change it at any time; disclosure may be a legal duty, e.g. under article 50 of the EU
AI Act. [What is written](render.md#the-ai-narration-mark-and-how-to-check-a-film).

## Secret scan

After every render Cueline reads the film and the files beside it for secrets.
`"encoding": { "secretScan": { "mode": … } }` is `"warn"` by default; `"fail"` sets a film with a finding
aside and stops the render, and `"off"` does not look.
[What is scanned](render.md#before-publishing-scan-the-film-for-secrets).

## Where things live

Everything of Cueline's sits in one folder, `.cueline`, beside `cueline.json` — the way `.github`
or `.vscode` hold theirs. `cueline.json` stays in the project root and still marks it.

```
project/
  cueline.json          settings, and the mark of the project's root
  .cueline/
    scripts/            helper scripts, committed          — {scripts}
    assets/             boards, slides, logos, committed    — {assets}
    cache/              never committed (.cueline/.gitignore)
      work/<story>/     a story's working files: steps, voice, recording, timeline
      speech/           every clip ever said
      tmp/              files that live for one command
  Stories/ Pages/
repository/artifacts/films/<story>/<language>/   the finished films
```

Every folder can be moved in `cueline.json`. Paths are relative to the folder `cueline.json` is in,
or absolute:

| Key | Default | What it is |
|---|---|---|
| `paths.films` | `artifacts/films` at the repository root | finished films, `<story>/<language>/` below it |
| `paths.film` | `{slug}/{lang}/{slug}-{lang}` | what a film is called and where below `paths.films` it goes; see [Naming films](#naming-films) |
| `paths.cache` | `.cueline/cache` | working files, spoken clips, temporary files; pruned, never committed |
| `paths.assets` | `.cueline/assets` | pictures and pages stories use; `{assets}` in `look` |
| `paths.scripts` | `.cueline/scripts` | helper scripts; `{scripts}` in an engine's `args` |
| `cacheDirectory` | `<paths.cache>/speech` | spoken clips — point it at a shared folder and nobody pays twice |
| `cache.retentionDays` | `90` | days a clip or a story's working files are kept after their last use; `0` keeps everything |

```jsonc
{
  "paths": { "scripts": "../.cueline/scripts" },
  "cache": { "retentionDays": 90 },
  "engines": {
    "house": {
      "command": "powershell",
      "args": ["-NoProfile", "-File", "{scripts}/Invoke-HouseVoice.ps1", "-Voice", "{voice}", "-Out", "{out}"],
      "extension": "wav"
    }
  },
  "look": { "watermark": { "file": "{assets}/logo.png" } }
}
```

A watermark that says something rather than shows a logo (`"notice"` or the page Cueline ships) takes
its plate and its type from `cueline.json`, the brand filling whatever is left out, and sits in any of
nine places; with `"dodge": true` it steps aside for a step whose target lies under it:

```jsonc
"watermark": {
  "notice": { "en": "© Example Ltd." },
  "position": "bottom-center",   // top-/middle-/bottom- + left/center/right, or "center"
  "background": "none",          // a CSS colour, or "none" for no plate
  "font": { "family": "Inter", "sizePx": 20, "color": "#ffffff", "weight": "600" },
  "dodge": true
}
```

All of it can be set per line, per story (`[CuelineSetting("look.watermark.position", "top-right")]`)
and per variant, `"file"` included.

(`house` is an engine of your own — a program Cueline runs. Azure, ElevenLabs, Google, OpenAI, Windows voices (`windows`), Cueline Voice (`cueline-voice`) and
Piper need no `engines` entry; see [Voices](narration.md#voices).)

- **Engines start in the project.** A script or a model named by a relative path is found relative
  to `cueline.json`, whichever folder `cueline` was typed in. A command given by a relative path
  (`tools/piper/piper`) is resolved the same way; a bare name is looked up on the PATH; absolute
  paths are used as they are. `{root}`, `{scripts}`, `{assets}` and `{cache}` work in `command`, `args`
  and in the files `look` names.
- **Placeholders are plain text.** `{root}`, `{scripts}`, `{assets}` and `{cache}` are replaced by the
  folder as it is — no quotes added, nothing escaped — before `{voice}` and `{out}`. As a separate
  argument (`"-File", "{scripts}/X.ps1"`) that is always safe. Inside a script passed as one string
  (`"-Command", "& '{scripts}/X.ps1' ..."`) quote it yourself, and know that a folder with an
  apostrophe in its name breaks single quotes; prefer `-File` with separate arguments.
- **Pruning is careful.** After a successful `cueline render` or `cueline speak` — never before, so a
  clip restored from a backup with an old date is used, and so kept — Cueline removes spoken clips and
  story folders unused for `cache.retentionDays`, and its own `cueline-*` temporary files older than a
  day. Only in a cache folder Cueline made: it writes `CACHEDIR.TAG` and a `.gitignore` of `*` when it
  creates the folder, and a folder without the tag is never pruned (the run warns). Links (junctions,
  symbolic links) are never followed, a speech cache moved elsewhere with `cacheDirectory` is shared
  and never pruned, and `cacheDirectory` may not point into `work/` or `tmp/`. Every use of a clip
  counts as use, so a sentence that is in every film never expires.
- `cueline doctor` prints every folder as resolved, the cache's size and the retention — from
  anywhere inside the project.

### Asking Cueline about the films: `cueline describe`

A project's own scripts — a page that lists the films, a step that uploads them, a check that every
film is rendered — should never work out Cueline's layout themselves or read its working files. They
ask:

```
cueline describe [<assembly>] --json [--story <slug>] [--lang <code>]
```

Without an assembly the project is found from the folder the command runs in: a project whose
stories are played through `"test.command"` is asked for them through the [recording
contract](contract/README.md) (a listing run, then a describing run per
story — the tests' own output goes to the error stream, never into the JSON); otherwise the newest
build of its test project is read, as `cueline mcp` finds it. Without `--json` it prints a short
summary for a person. The JSON is UTF-8 whenever it goes to a file or a pipe, whatever the console's
code page.

The answer always has the same shape; `--story` and `--lang` only leave things out:

```jsonc
{
  "config": {                 // cueline.json as the films are made with it: every default filled in
    "paths": { "root": "<abs>", "films": "<abs>", "film": "{slug}/{lang}/{slug}-{lang}",
               "cache": "<abs>", "assets": "<abs>", "scripts": "<abs>", "speech": "<abs>" },
    "project": { ... },       // exactly as written, or null
    "lines": { "<name>": { ... } },   // each line's settings: the line laid over the file
    ...
  },
  "stories": [{               // by order, then slug
    "slug": "intro", "class": "Intro", "type": "Tutorials.Intro",   // class and type: null outside .NET
    "line": null, "order": 1, "number": "01",
    "titles": { "en": "...", "pl": "..." }, "languages": ["en", "pl"],
    "descriptions": { "en": "...", "pl": "..." },   // declared, else the first paragraph of the narration
    "meta": { "category": "company" },
    "settings": { "look.highlight": "outline" },   // the story's own [CuelineSetting]s
    "steps": [{ "n": 1, "chapter": { "en": "..." }, "narration": { "en": "..." },
                "frames": { "en": { "screen": "<abs>/frames/step-01.png", "control": "<abs>/frames/step-01-control.png",
                                    "exists": { "screen": true, "control": false } } },
                "startMs": { "en": 4200 } }],   // where the step starts in each film cut so far
    "files": { "en": { "film": "<abs>.mp4", "vtt": "<abs>.vtt", "description": "<abs>.description.txt",
                       "variants": { "short": "<abs>.mp4" },
                       "exists": { "film": true, "vtt": true, "description": true, "variants": { "short": false } } } },
    "measure": { "exists": true, "path": "<abs>", "at": "...", "stale": false, "reason": null },
    "lastRender": { "at": "2026-11-12T10:42:07Z", "ok": false, "reason": "The story did not play: ...", "seconds": 61.5 },
                              // null when not rendered since this was kept
    "problems": []            // why this story's film cannot be placed (a line not in cueline.json)
  }]
}
```

- **Paths are where the files are, or will be once rendered** — absolute, with `exists` beside them.
  A film goes where `"paths.film"` puts it, numbered by its place in its line; its frames are in
  `frames/` beside it, or in `<film>.frames/` when the pattern puts several films in one folder.
- **Settings are resolved**: each story's film is placed with its line and its own settings laid over
  the file, and each variant with the variant laid on top.
- **One story that cannot be placed** — it names a line `cueline.json` does not have — says why in its
  `"problems"`, with no steps or files; every other story is described as always.
- **`"lastRender"`** is how the story's last `cueline render` went — one film or a [queue](render.md#many-films-one-after-another-a-queue) —
  read from `last-render.json` in its working folder: when, whether it worked, why not in one line,
  and how long it took. `null` for a story not rendered since Cueline started keeping it, and a render
  refused before anything ran leaves none.
- **`"project"`** is yours: any JSON, in any shape, kept beside the settings. Cueline never reads it,
  the schema and `cueline doctor` never call anything in it a typo, and `describe` hands it back
  exactly as written — the place for what your scripts need to know about the project (an owner, a
  site's address, a category's label).

### The index of films: `cueline index`

One HTML page that lists every film of the project:

```jsonc
"index": {
  "path": "../../artifacts/index.html",            // relative to the project; left out: index.html in the films folder
  "title": { "en": "Help films", "pl": "Filmy pomocy" },
  "intro": { "en": "Every film, with its pictures and subtitles." },
  "search": true,
  "show": { "films": true, "variants": true, "formats": true, "subtitles": true, "frames": true, "posters": true, "folders": false },
  "extra": [ { "title": { "en": "Screenshots for the product page" }, "folder": "../../artifacts/landing-screens", "files": "*.webp" } ]
},
"lines": {
  "internals": { "index": { "title": { "en": "For the team" }, "show": { "frames": false } } }
}
```

- **A way to the folder.** `"show": { "folders": true }` puts an "Open folder" link beside every film
  and every folder of `extra`. A page cannot start Explorer, so it is a plain link to the folder: opened
  from disk, the browser lists the folder and its files.
- **One file, nothing beside it.** Everything the page shows is written into it; films, pictures and
  files are linked relative to the page, so the folder can be moved, copied or zipped and the page
  still works opened from the disk (`file://`), with no server and no prompt to choose a folder.
- **A tab per line** (one tab when there are no lines), each with **Films** — a card per story, its
  poster, number, title and length; a click plays it — and **Materials**: per film its variants,
  vertical and square versions, subtitles, poster, guide and every step's picture with its chapter and
  what is said over it, each step with a link that plays the film from there. Then the project's own
  files, only where `"extra"` names them: a folder, and which files of it (`"*.webp"`, or a list) —
  names or wildcards only, no folders or `..` in them, which `cueline doctor` says before a film is made.
- **The header** has the logo, the title and the intro in each language, with a switch when there is
  more than one; a film missing in the chosen language is shown in another, marked with its code.
- **The search** goes through titles, numbers, slugs, meta, chapters and every sentence of narration;
  a result names the step, and a click opens the film at the moment that step starts.
- **Everything is on unless switched off**: every `"show"` key, and `"search"`. A line changes what its
  own tab shows — `"show"`, `"extra"`, and its tab's `"title"` and `"intro"` — as in `"internals"`
  above; `"path"` and `"search"` are one for the whole page.
- **The page is styled with `--cueline-*` CSS variables** (`--cueline-background`, `--cueline-surface`,
  `--cueline-text`, `--cueline-muted`, `--cueline-accent`, `--cueline-font-heading`,
  `--cueline-font-body`, `--cueline-logo`), each with Cueline's own value as the fallback, and its
  `<body>` has the class `cueline-index`.

**Cueline keeps it up to date.** The cut writes a small manifest beside every film,
`<film>.film.json` — the story, language, line, number, title, description, meta, the files made with it and where
each step starts in the finished film, the opening video and title card counted — and the page is made
from those manifests alone, never from the stories' code, so it needs neither the test assembly nor a
build. With `"index"` in `cueline.json` (at the top or in a line), every `cueline render` and
`cueline cut` — one film, frames only, or a variant — writes the page again at the end; without it
nothing new is written. `cueline index` writes it on demand, and `--renew-index` on `render` and `cut`
does the same after the film when `cueline.json` has no `"index"`. A manifest goes with its film: a
new cut takes both away first. Manifests are looked for below the films folders, never in
`node_modules`, `.git`, `bin`, `obj` or hidden folders, and a page that cannot be written after a film
is a warning: the film is made all the same.

### Naming films

`paths.film` is a pattern relative to `paths.films` whose last part is the film's name; `{slug}`,
`{lang}` and `{number}` are filled in. `{number}` is the story's place in its line: the stories of the
line, ordered by `[CuelineStory(Order = ...)]`, are numbered 1, 2, 3 …, zero-padded to two digits
(three once a line has a hundred), each line counted on its own — so `Order = 130` on the fifteenth
story is `15`, and two stories with the same `Order` stand by slug. A story without an `Order` has no
number, and the separator beside `{number}` goes with it.

```jsonc
{ "paths": { "films": "artifacts/filmy", "film": "{number}-{slug}-{lang}" } }
```

With that, `cueline render` writes `artifacts/filmy/15-company-settings-pl.mp4` — a whole line in one
folder. Films that share a folder name their guide and pictures after themselves
(`15-company-settings-pl.guide.md`, `15-company-settings-pl.frames/`), and cutting a film again takes
away only that film's files (film, subtitles, poster, social versions, guide, pictures) — under its
old number too, when the story moved in its line, its variants there with it — never its variants under
its current number, never a neighbour's, and never the folder. As long as the folders name both `{slug}` and `{lang}`, as the default `{slug}/{lang}/{slug}-{lang}` does,
every film keeps a folder of its own with `guide.md` and `frames/`. `cueline scan`,
`cueline whats-new` and the MCP server find a film wherever the pattern put it.

Two rules keep one story's films from being taken for another's. `{number}` goes before `{slug}` or in
a part of its own, never right after it (`{slug}-{number}`): a slug may end in digits, and
`intro-2-en` could be story `intro-2` or story `intro` numbered 2. And a slug has no `.` in it — a
film's files are told apart by what follows the first `.` after its name — so `[CuelineStory(Slug =
"intro.v2")]` is refused; write `intro-v2`.

### Your editor knows every key

`cueline.json` has a schema: [`cueline.schema.json`](schema/cueline.schema.json), published at
`https://cueline.maybesolutions.com/docs/schema/cueline.schema.json` and shipped inside the `cueline`
tool package (`schema/cueline.schema.json`). `cueline init` writes it as the first key:

```jsonc
{
  "$schema": "https://cueline.maybesolutions.com/docs/schema/cueline.schema.json",
  "languages": ["en"]
}
```

With it, Visual Studio and VS Code suggest every key as you type, offer the values a key takes
(`"engine"`: `piper`, `azure`, `elevenlabs`, `google`, `openai`, `windows`, `cueline-voice`; `"highlight"`: `dim`, `outline`, `none`;
`"slateCheck"`, `"frameGuard"`, `"scroll"`, inset and watermark positions), show the default, and explain each key when
you point at it — the explanation of `"voice"` says to run `cueline voices` for the names. A key the
schema does not know is underlined; the schema also tells VS Code that comments and trailing commas
are fine. Values are offered in lower case, as written here; Cueline also accepts them in any case.
A project made before the schema existed only needs the `"$schema"` line added.

The address always serves the schema of the newest Cueline on `main`. A key added there before a
release can be suggested by the editor while your installed `cueline` does not read it yet; `cueline
doctor` checks against the schema built into the tool you have.

`cueline doctor` says the same about a key Cueline does not read — a typo such as `"higlight"` would
otherwise be ignored without a word:

```
setting          WARNING — "look.higlight" in cueline.json is not a setting Cueline reads; a typo? (see https://cueline.maybesolutions.com/docs/schema/cueline.schema.json)
```

### What the machine must have: `"requires"`, and the checks before recording

A missing font fails nothing: the browser draws the pages and every card in a fallback face, and
the film comes out looking wrong. Name the fonts the project is drawn in, and the machine is checked
for them:

```jsonc
"requires": { "fonts": ["Inter", "JetBrains Mono"] }
```

`cueline doctor` says each one is found or missing, with the fix. It asks the machine that records
and cuts — with `--isolated` that is still this machine, because the cards are drawn and
photographed here: on Windows the font registry (installed for every user, `HKLM`, or for you,
`HKCU`) and your own fonts folder, on Linux `fc-list` (or the font folders when there is none), on
macOS the font folders. A family is found when an installed name begins with it, in any case and
ignoring spaces and hyphens: `"Inter"` is found in `Inter Bold (TrueType)` and in `InterVariable.ttf`.
Where reading Windows settings is blocked (an AI assistant's sandbox), doctor and render warn that the
fonts were not checked, and go on.
Doctor also names every mistake in `"lines"` and `"variants"` at once (`setting  PROBLEM — …`).

**`cueline render` runs the checks that would stop the film itself, before a word is said or a frame
recorded**, and refuses with the whole list when one fails:

```
This machine cannot make the film yet, so nothing was said or recorded:
  - the font "Inter" ("requires.fonts") is not installed — install the font "Inter" on this machine (for you or for every user), or take it out of "requires.fonts" in cueline.json
'cueline doctor' says the same, with everything else it checks.
```

What stops a render: ffmpeg or ffprobe missing (not for `--frames-only`, which needs neither); the
Chromium a .NET story's Playwright drives not installed; libass missing when vertical or square
versions are asked for; a font of `"requires.fonts"` missing; a mistake in `"lines"` or
`"variants"`; and, only in a project that sets `"desktop": { "requireScale100": true }`, a desktop
story recorded on this desktop with the primary display scaled to anything but 100 % (without that
key it is a warning; see [Recording a Windows desktop](desktop.md#recording-a-windows-desktop-the-light-and-the-frame-guard)).
A missing speech key only gets a warning: a film whose every sentence is already
cached needs none, and the narration — made before the recording — stops by itself when a sentence
does. The rest of doctor (Do Not Disturb, OCR, the Sandbox) stays advice. There is no switch to skip
the checks: each one is something the run would trip on later anyway, after paying for speech or
recording for minutes. 

### Lines and a story's own settings

One `cueline.json` serves every film, and a film may still differ: a line of films (`"lines"`) changes
what its stories share, and a story changes what is its own with `[CuelineSetting]`.

```jsonc
{
  "capture": { "width": 1920, "height": 1080 },
  "lines": {
    "admin": { "url": "https://admin.example.com", "capture": { "height": 900 }, "look": { "scroll": "center" } }
  }
}
```

```csharp
[CuelineStory(Line = "admin")]
[CuelineSetting("capture.width", "1280")]
[CuelineSetting("look.highlight", "outline")]
public sealed class ManagingUsers : PlaywrightStoryTest { /* ... */ }
```

The story is recorded at 1280×900 on the admin address, scrolled to the centre and lit with an outline.
The layers are always the same, in this order: `cueline.json`, the story's line (or the line marked
`"default": true` for a story that names none), the story's `[CuelineSetting]`s, and — only when a film
is cut — the variant. Objects are merged key by key, a list or a value replaces what was there, and
`null` switches a setting off.

- **The test lays them itself.** Playwright, Selenium and desktop runs read the story's line and
  settings from its attributes and lay them over the `cueline.json` they find above their build folder:
  the picture's size, the address, `look.highlight`, `look.outline`, `look.click`, `look.scroll`, `look.redact`,
  `desktop.frameGuard` and the languages take effect in the browser or on the desktop. Run from an IDE,
  with no `cueline` around, the story is recorded with the same settings as under `cueline render`.
- **The command line lays the same ones.** It reads the line and the settings from `steps.json`, so the
  narration is said in the story's voices, the Sandbox window fits the story's picture, and the film is
  cut at the size it was recorded at.
- **A variant never reaches the recording.** It is cut from the recording that already exists; it may
  change only what the cut reads.
- **What may not differ** is refused when the story is read: an unknown key (with the one it most likely
  meant), a key of the whole project — the cache, the brand, where the index goes — and a key set twice.
  A line may change what its own tab of the [index](#the-index-of-films-cueline-index) shows. The
  working folder (`paths.cache`) is one for the whole project, so the test and `cueline` always meet in it.

TypeScript stories say the same with `line` and `settings` in their options; see
[docs/typescript](typescript/README.md#a-storys-line-and-its-own-settings).

### Meta, settings and lines checked at build

`[CuelineMeta]` can say anything about a story: a category, an audience, a place in a menu. Declare the
names in `cueline.json` and every story is checked against them **while it compiles**. The same build
also checks every `[CuelineSetting]` key and value, every `Line = ...`, and duplicate `Order` values within a line:

```jsonc
"meta": {
  "category":  { "required": true, "values": ["company", "customers"] },
  "menuOrder": { "type": "int", "default": 0 }
}
```

```
Stories/AddCompany.cs(12,2): error CUE003: Meta "category" of story "add-company" is "klienci", which is not allowed in cueline.json. Allowed: company, customers.
```

A line can change a declaration field by field (`"lines": { "internals": { "meta": { "category": { "required": false } } } }`).
Defaults are filled in when a story is read. `cueline stories` runs the same checks for stories in other
languages. Every code, CUE001 to CUE021, is described in [docs/meta](meta/README.md).
