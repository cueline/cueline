# The recording contract

**Contract version 0.1** — every file below carries `"cueline": "0.1"`.

Cueline is two programs that never share memory. The **tests** play a story in a real browser (or
desktop) and write down what happened; **`cueline`** says the story, cuts the film, and writes the
subtitles and the guide. Between them there are only files in folders and a handful of environment
variables. That is this contract, and it is the whole of what a Cueline SDK in another language —
TypeScript, Python, Java — has to keep. The narration, the speech cache, the cut, the guide and the
standalone renderer are already done.

The same page is served at <https://cueline.maybesolutions.com/docs/contract/>, beside the JSON Schemas
it names. The .NET SDK keeps this contract too: its files are validated against these schemas on every
build (`test/conformance/Contract.cs`).

## Files

| File | Written by | Into | Schema |
|---|---|---|---|
| `steps.json` | the test, on a describing run (or the .NET reader) | `CUELINE_WORK` | [`steps.schema.json`](steps.schema.json) |
| `voice.json` | cueline, before any recording | `CUELINE_WORK` | [`voice.schema.json`](voice.schema.json) |
| `actions.json` | the test, on a measuring run | `CUELINE_WORK` | [`actions.schema.json`](actions.schema.json) |
| `timeline.json` + `record/*` | the test, on a filmed run | `CUELINE_OUT` | [`timeline.schema.json`](timeline.schema.json) |
| `stills.json` + `stills/*` | the test, on a frames-only run | `CUELINE_OUT` | [`stills.schema.json`](stills.schema.json) |
| `redactions.json` | the test, when it covered anything | `CUELINE_OUT` | [`redactions.schema.json`](redactions.schema.json) |
| `stories.json` | the test, on a listing run | `CUELINE_OUT` | [`stories.schema.json`](stories.schema.json) |
| `failure.json` + `failure.png` | the test, when a measuring, filmed or frames-only run stopped on a step (optional; removed when the next run starts) | `CUELINE_OUT` | the .NET SDK's `FailureDocument` (`src/core/Cueline/Artifacts/Documents/FailureDocument.cs`); read by `cueline render` and `cueline mcp` |

The environment is described the same way, in [`environment.schema.json`](environment.schema.json).

### How every file is written

- UTF-8 **without** a byte order mark, `\n` line endings.
- Property names in camelCase; a value with nothing to say is **left out**, never `null`, `false` or
  `[]` (`closeUp` is `true` or absent). The schemas say which fields are required: exactly those the
  .NET SDK always writes.
- `"cueline": "0.1"` first in every file. The renderer refuses a version it was not built against.
- Times are whole milliseconds; boxes are whole pixels of the recorded picture.

Only `steps.json` is compared byte for byte (see [Conformance](#conformance)), so only there does
formatting matter: two-space indentation, `"key": value`, non-ASCII letters written as they are, and
properties in the order the schema lists them.

## Environment

`cueline render` sets these for every run of a test, whatever language it is in:

| Variable | What it says |
|---|---|
| `CUELINE_DESCRIBE` | write `steps.json` into `CUELINE_WORK` and play nothing |
| `CUELINE_MEASURE` | play once unfilmed at a viewer's pace; write `actions.json` into `CUELINE_WORK` |
| `CUELINE_RECORD` | film: videos into `CUELINE_OUT/record/`, then `timeline.json` into `CUELINE_OUT` |
| `CUELINE_FRAMES` | photograph each step: `stills/` and `stills.json` into `CUELINE_OUT`, no film |
| `CUELINE_LIST` | write `stories.json` into `CUELINE_OUT` and play nothing |
| `CUELINE_STORY` | the slug of the story to play (absent on a listing run) |
| `CUELINE_LANG` | the language being filmed, for a story filmed per language; absent otherwise |
| `CUELINE_WORK` | the story's working folder |
| `CUELINE_OUT` | this run's folder: `CUELINE_WORK`, or `CUELINE_WORK/<language>` when `CUELINE_LANG` is set |
| `CUELINE_PROJECT` | the folder `cueline.json` is in |

Exactly one of the first five flags is set; a flag counts as set when its value is anything but
empty, `0` or `false`. Every folder is an absolute path that exists when the test starts. With none of
them set, a test is a plain test: it records nothing and draws nothing into the application.

Inside Windows Sandbox (`cueline render --isolated`, which plays .NET stories only) `CUELINE_SANDBOX`
is `1` for the whole machine, so a story — and the application it drives — can tell it runs there.

`cueline` itself reads the speech keys — `CUELINE_AZURE_SPEECH_KEY`, `CUELINE_AZURE_SPEECH_REGION`,
`CUELINE_ELEVENLABS_API_KEY`, `CUELINE_GOOGLE_TTS_API_KEY`, `CUELINE_OPENAI_API_KEY` — which a test never needs.

## One render, run by run

```
cueline render <slug>          # in a project whose cueline.json has "test": { "command": ... }
```

1. **Describe.** `CUELINE_DESCRIBE` — the test writes `steps.json`: the story as it reads, each step
   numbered from 1 with off-camera work left unnumbered.
2. **Speak.** cueline says every cue and writes `voice.json` (no test runs).
3. **Measure.** `CUELINE_MEASURE`, only when `actions.json` is missing or its `story` fingerprint is
   not the SHA-256 of the current `steps.json` — the test plays every step at a viewer's pace and
   writes how long each action took.
4. **Record.** `CUELINE_RECORD` (with `CUELINE_LANG` once per language when `perLanguage` is true) —
   the test films the story and writes `timeline.json`.
5. **Cut.** cueline cuts the film, the subtitles, the chapters, the description and the guide (no test runs).

Before each run cueline deletes the file that run must write, and after it requires that file: a test
command that exits 0 without playing the story is refused, never cut. A non-zero exit code stops the
render.

### What a filmed run does

- **Before the first step of each take**, hold up the **clapperboard**: a full-viewport card of
  `#ff00ff`, kept up long enough for the recorder to have started (4 s by default), then taken down;
  write the take-clock time it came down as `slateEndedAtMs`. The renderer finds the last magenta
  frame in the video and lines the two clocks up. `src/core/Cueline/Browser/slate.js` is the card, ready to
  inject.
- **Each step**: note `startMs`, wait (when `actions.json` and `voice.json` say so) so the action ends
  with its sentence, act, note `actionEndMs`, wait until the step's narration is over — `voice.json`'s
  `languages[CUELINE_LANG].steps[].ms`, or `longestPerStep` when filming once for every language — add
  the step's `holdMs` and a short beat, note `endMs`.
- **Marked words**: a cue may mark a word with `[[at:name|words]]` (`[[at:words]]` for an unnamed
  one). `voice.json`'s `steps[].marks` gives the moment it is said, by name, in milliseconds from the
  step's `startMs` — the language's own, or for a recording that serves every language the first
  language that marks the step. Do what the story attached to that name at that moment, beside the
  step's action. Word times are in `clips[].words`; `wordsEstimated` says they were worked out from
  the length of the words.
- **Off-camera work** is played fast and written as a cut (`fromMs`, `toMs`) that the renderer lifts
  out.
- **Marks**: the boxes a step touched, in the picture's pixels — what a close-up is framed on and the
  guide's picture of a control is cropped from.
- **Videos** go into `CUELINE_OUT/record/`, one file per take, in any format ffmpeg reads, at the size
  of `capture` in `cueline.json`. `takes[].video` names the file.
- The cursor (`cursor.js`), the light (`look.js`) and the filming notice (`filming.js`) in
  `src/core/Cueline/Browser` are plain JavaScript with no dependencies: inject them rather than rewrite them,
  and a film from your SDK looks like one from the .NET SDK.

## `cueline.json` for a project with no .NET

```jsonc
{
  "$schema": "https://cueline.maybesolutions.com/docs/schema/cueline.schema.json",
  "languages": ["en", "pl"],
  "capture": { "width": 1280, "height": 800 },
  "test": {
    "command": "npx playwright test -g {story}",   // run through sh -c (cmd /c on Windows)
    "cwd": "web",                                   // relative to cueline.json; the project when left out
    "env": { "BASE_URL": "http://localhost:3000" }  // CUELINE_* are set after these and win
  }
}
```

`{story}` becomes the slug and `{lang}` the language being filmed (empty when none), for a test runner
that filters on its command line: `pytest -k {story}`, `mvn -q test -Dtest={story}`. A runner that
cannot filter plays only the story named in `CUELINE_STORY`.

`cueline stories` (no assembly) lists what the tests write into `stories.json` on a listing run.

`cueline describe --json` (no assembly) asks the same way — one listing run, then a describing run
(`CUELINE_DESCRIBE`) per story — and answers with every film, its steps and where its files go; the
tests' own output goes to the error stream, so the JSON stays clean.

## The standalone renderer

Each GitHub Release carries `cueline` as one self-contained program per platform —
`cueline-<version>-win-x64.zip`, `-linux-x64.tar.gz`, `-osx-arm64.tar.gz`, `-osx-x64.tar.gz` — with the
Playwright driver beside it for the parts of a film drawn from HTML (title cards, agendas, HTML clips).
Unpack it anywhere and run it; nothing needs .NET. It also needs ffmpeg, and a speech engine unless
`--silent`. Rendering a .NET assembly still needs the .NET SDK, because it runs `dotnet test`; the path
above does not.

## Conformance

The cases in [`test/conformance/`](https://github.com/cueline/cueline/tree/main/test/conformance) are the
measure of an SDK:

- **Byte for byte**: `steps.json`. The same story, written in your language, has to read into the
  case's `steps.json` without a byte of difference — it depends on nothing but the story.
- **Byte for byte, given the files**: the plan, the subtitles and the guide. The renderer makes them
  from `steps.json`, `voice.json` and the timeline, so an SDK that writes those files gets them for
  free — the suite proves it by playing every case back through `test.command`
  (`test/conformance/fixtures/replay.py`, a test command written in Python).
- **Never byte for byte**: `timeline.json`, `actions.json` and the videos. They are measured in a real
  browser, on a real machine, and no two runs measure them the same. They are held to their schemas,
  and to the same steps and the same boxes (`test/integration/browser/SeleniumTests.cs` plays one
  story on Playwright and on Selenium and compares what each touched).

[`@cueline/e2e`](https://github.com/cueline/cueline/tree/main/packages/e2e) is the contract kept for
TypeScript, on Playwright Test and on Cypress: its tests describe the Atlas story of the first case,
`01-reading-an-entry`, through both runners and compare the `steps.json` each writes with the case's, byte for byte, and
`packages/e2e/scripts/conformance.js` holds any TypeScript project's stories to the cases. See [TypeScript: Playwright Test and Cypress](../typescript/README.md).
