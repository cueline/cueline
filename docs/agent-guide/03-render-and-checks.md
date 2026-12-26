# 03 – Render and checks

## Render

```
cueline render <assembly> <slug>                 # .NET: say it, record it, cut a film per language
cueline render <slug>                            # a project played through "test.command" (TypeScript): no assembly
```

`render` is three parts, each also a command of its own:

| Command | What it does |
|---|---|
| `cueline speak <assembly> <slug>` | says the narration (cached; only new sentences cost anything) |
| `cueline render …` | says it, records the story against it, cuts the films |
| `cueline cut <assembly> <slug>` | cuts again from the recording and narration there are — no browser, no speech |

Use `cut` after changing only what the cut reads (`look`, `encoding`, `subtitles`, `guide`, a
variant); the recording stays.

### Options

| Option | What it does |
|---|---|
| `--frames-only` | the written guide only: every step played and photographed, no narration, no film — the first thing to run |
| `--lang <code>` | one language instead of every one in `"languages"` |
| `--silent` | no narration: film, guide and pictures only |
| `--no-measure` | skip timing the actions first (quicker; each step acts before its sentence) |
| `--formats vertical,square` | also a vertical (1080x1920) and/or square (1080x1080) version, subtitles burned in; overrides `"encoding.formats"` |
| `--variant <name>` | cut a variant from `"variants"` as `<film>-<name>.mp4`, from the existing recording |
| `--export mkdocs\|docusaurus\|docfx` | the guide for a documentation site too, beside `guide.md` |
| `--isolated` | record inside Windows Sandbox: nothing of the machine in the frame |
| `--strict` | fail a film that does not run smoothly instead of keeping it with a `WARNING:` (also on `cut`) |
| `--renew-index` | write the index of films afterwards |

## Many films: the queue

```
cueline render <assembly> checkout settings orders --lang pl
cueline render <assembly> --all --timeout 90 --strict
```

Every option applies to every film. A failed film does not stop the queue (`--stop-on-error` does);
`--timeout <minutes>` limits each film; a file named `STOP` in `.cueline/cache/` stops after the film
being made. The summary ends with `ok`, `FAILED` or `skipped` per film and goes to
`.cueline/cache/queue.json`; the exit code is 1 when any film failed.

## Encoding

`"encoding"` in `cueline.json`: `fps` (30), `codec` (`libx264`), `crf`, `preset`, `args`,
`audioBitrate`, `formats`, `slateCheck`, `secretScan`. `"encoding.fps"` is also the rate every take is
recorded at — see [02](02-scenes-and-animations.md). The picture's size is `"capture"`, not here.

## The checks after a cut

Read the render's output to the end; these lines say whether the film may be published.

| Check | Line | Default | What to do |
|---|---|---|---|
| Frames from the browser | `frames <lang>  take N: … longest gap … ms` | always printed | a gap well over one frame is a stall: lighten the page ([02](02-scenes-and-animations.md)) |
| Smoothness | `smooth <lang>  no repeated frames in motion …` or `WARNING: … does not run smoothly …` | warn | `--strict` fails it; the film goes to `<film>.rejected.mp4` in the run folder |
| Clapperboard leak | an error naming the take, or `WARNING:` | `"encoding.slateCheck": "fail"` | the film is set aside as `<film>.rejected.mp4`; `"warn"` keeps it, `"off"` does not look |
| Secrets (OCR on Windows; subtitles everywhere) | `frame mm:ss  visible …`, `found …` | `"encoding.secretScan": { "mode": "warn" }` | `"warn"` reports and keeps the film, `"fail"` sets it aside, `"off"` does not look; `"allow"` lists regular expressions for demo values |
| Redaction | `redacted <lang>  N place(s) covered` or `WARNING: redaction …` (nothing was covered, a selector the page cannot read, a desktop control never found) | when covering was asked | what the warning names is NOT covered: fix the selector, pattern or control before publishing |
| YouTube chapters | `WARNING: chapters <lang>: …` | when the film has chapters | YouTube wants at least three, each ten seconds; the file is written anyway |
| Agenda | `WARNING: the agenda of step N lists nothing …` | when there is an agenda | no chapter follows it in that language |

`cueline scan <film.mp4 | slug>` runs the secret scan on demand (exit code 1 when it finds something).
OCR misses small or styled text: a clean scan means nothing was read, not that nothing is there.

## Where the files are

| What | Where |
|---|---|
| Finished films | `artifacts/films/<story>/<language>/<story>-<language>.mp4` (`paths.films`, `paths.film`) |
| Beside each film | `.vtt`, `.srt`, `.chapters.txt` (with chapters), `.description.txt`, `.film.json`, `guide.md`, `guide.html`, `frames/` (step pictures), `.vertical.mp4` / `.square.mp4`, variants `<film>-<variant>.mp4` |
| Working files of a story | `.cueline/cache/work/<slug>/`: steps, voice, recording, timeline (`"frames"` per take), `failure.json` + `failure.png` after a failed step, `<film>.rejected.mp4` for a film set aside |
| Spoken clips | `.cueline/cache/speech/` (`cacheDirectory`) |
| The last queue | `.cueline/cache/queue.json` |

Do not work the layout out by hand in scripts — ask Cueline:

```
cueline describe [<assembly>] --json [--story <slug>] [--lang <code>]
```

It lists every film with its files, what it says, the settings it is made with and its last render.
