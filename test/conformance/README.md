# Conformance

The pattern every implementation of Cueline is held to. It owns no story and no application: the
stories are the Atlas example's (`test/fixtures/atlas`, on the reference site in `test/site`) — the
same ones every SDK will carry — and the cases are what one render of each wrote, frozen as plain files.

```
test/conformance/cases/
  01-reading-an-entry/
    steps.json        ← what the story reads into          (SDK output)
    en/timeline.json  ← where each step landed in the video (measured, input only;
    pl/timeline.json     one per language, because this story is filmed per language)
    voice.json        ← how long every clip was             (renderer input)
    render.json       ← everything else the renderer was told: pause, size, card, clapperboard
    expected/en/      plan.json  subtitles.vtt  guide.md         (renderer output)
    expected/pl/      …
  02-reading-two-entries/
```

| Case | What it pins down |
|---|---|
| `01-reading-an-entry` | filming per language, a clip (an HTML animation) where its step stands, an agenda, an inset photographed during the run, a cover (`Redact`), a close-up, a hold, a part off camera, chapters |
| `02-reading-two-entries` | filming per language, a close-up, two takes joined into one film |

## What is checked

```
dotnet test conformance --filter Category=Conformance
```

- **Story side** — each story still reads into its `steps.json`, byte for byte. This is what an SDK
  in another language is held to: the same story, written in that language, has to produce the same
  file. Reading a story needs no browser, so this half never touches the network.
- **Renderer side** — each frozen run still cuts into the same `plan.json`, `subtitles.vtt` and
  `guide.md`, in every language. No browser, no voice, no ffmpeg; the suite takes well under
  a second.
- Every story has a case, and every case has a story.
- **The contract** (`Contract.cs`) — every file of every case, and every file the .NET writers make,
  follows its JSON Schema in [`docs/contract`](../../docs/contract/README.md); every field the code knows
  is in the schema and nothing else is, and "required" is exactly what the code always writes; every
  `CUELINE_*` variable named in the source is in `environment.schema.json`.
- **The language-neutral path** (`LanguageNeutral.cs`) — every case is played back through
  `"test.command"`, by a test command written in Python (`fixtures/replay.py`, which also checks every
  variable it is given), and what it wrote must cut into the expected plan, subtitles and guide byte for
  byte. Needs Python 3 on the PATH (`python3`, or `python` on Windows).
- **Selenium** (`Selenium.cs`) — the Selenium example's story (`test/fixtures/atlas-selenium`)
  reads into its Playwright twin's `steps.json`, byte for byte.
- **Desktop** has no case. A desktop story builds only for `net10.0-windows`, and this suite runs on
  every system; what a desktop run writes goes through the same writers, which the contract checks
  above hold to their schemas. Desktop runs are covered by `test/integration/desktop` on Windows.

What can be byte-identical across implementations, and what cannot:

| | Across SDKs and drivers |
|---|---|
| `steps.json` | byte for byte — it depends on nothing but the story |
| `plan.json`, `subtitles.vtt`, `guide.md` | byte for byte, given the same `steps.json`, `voice.json` and timeline |
| `timeline.json`, `actions.json`, the videos | never — measured on a real machine; held to their schemas, and (for Selenium against Playwright) to the same steps and boxes in `test/integration/browser/SeleniumTests.cs` |

The timeline is never compared. It is measured from a real browser, and no two runs measure it the
same — which is exactly why it is frozen here as input.

## When a check fails

Either something broke, or something changed on purpose. If it was on purpose:

```
CUELINE_ACCEPT=1 dotnet test conformance --filter Category=Conformance
git diff test/conformance/cases
```

The patterns are rewritten instead of compared, and the change is reviewed where it belongs — in the
diff.

## Adding a case, or freezing one again

A new feature starts with a story in `test/fixtures/atlas` that uses it, then a render, then
a freeze:

```
dotnet build conformance
cueline render test/fixtures/atlas/bin/Debug/net10.0/Atlas.Example.dll <slug>
dotnet test conformance --filter "FullyQualifiedName~Freeze" -- xUnit.Explicit=only
```

Freezing needs the real thing — Chromium (headless), a voice and ffmpeg — because it measures
where the clapperboard was in each take's video, which no later run can work out again. The folder
is named `<order>-<slug>`, from `[CuelineStory(Order = …)]` and the class name.

The freeze is an explicit xUnit test (`[Fact(Explicit = true)]`), so an ordinary run reports it as
skipped and never rewrites a case. `-- xUnit.Explicit=only` is what lets the filtered run play it.

## For an SDK in another language

1. Read `cases/01-reading-an-entry/steps.json` next to
   `test/fixtures/atlas/Stories/ReadingAnEntry.cs` — that is the whole contract.
2. Write the two stories in your language, as `<language>/atlas` in your own project.
3. Make each one read into its `steps.json`, byte for byte.
4. The renderer side is already done: your SDK hands the same files to the same renderer binary —
   the standalone `cueline` from a GitHub Release, which needs no .NET. Name your test command in
   `cueline.json` (`"test": { "command": ... }`) and keep [the recording contract](../../docs/contract/README.md).

For TypeScript, `packages/e2e/scripts/conformance.js` plays a project's stories through their
`test.command` — listing, then describing each — and compares what they wrote with these cases, byte for
byte:

```
node packages/e2e/scripts/conformance.js <project> test/conformance/cases --every-case
```

The script needs nothing but Node and works for any project with a `test.command`, in any language.
