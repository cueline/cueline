# Rendering: queues, smooth motion and the secrets scan

## Many films, one after another: a queue

Name several stories, or `--all` for every one, and `cueline render` makes them in turn, each with its
own result — without a shell loop around it:

```
cueline render bin/Debug/net10.0/MyTutorials.dll checkout settings orders --lang pl
cueline render bin/Debug/net10.0/MyTutorials.dll --all --timeout 90
cueline render --all                      # stories played through "test.command": no assembly
```

- **Order.** The order the stories are named in. With `--all`: by line (the stories in no line first,
  then each line by name; a story naming none is in the default line), then by place in the line —
  `Order`, which the films' numbers follow, the stories without one after those with one — then by
  slug. Every name is checked first: a misspelt one stops the queue before anything is said.
- **Every option applies to every film**: `--lang`, `--silent`, `--no-measure`, `--frames-only`,
  `--export`, `--formats`, `--variant`, `--isolated`, `--strict`, `--renew-index` (once, at the end). What
  `doctor` would say is missing is checked once, before the first film.
- **A film that fails does not stop the queue.** It is listed as failed, with why in one line, and
  the next film starts. `--stop-on-error` starts no further film once one fails; the rest are listed
  as skipped.
- **`--timeout <minutes>`** limits each film on its own (none by default). A film over its time is
  failed; its test run is ended together with everything it started — the application under test
  included — so the next film starts on a clean desktop. Narration and the cut are not interrupted
  half-way; the time is checked before and after them.
- **`STOP`.** Create a file named `STOP` in the cache (`.cueline/cache/STOP`) and the queue stops
  cleanly after the film being made: no further film starts, the rest are listed as skipped, and the
  file is removed — it stops this queue, never the next. A `STOP` left from before a queue starts is
  removed at the start, and said so. The queue prints the file's full path as it begins.
- **At the end**, every film with `ok`, `FAILED` or `skipped`, how long it took and why:

  ```
  queue      88 film(s): 85 ok, 2 failed, 1 skipped  (2h 13m)
    ok       checkout     3m 12s
    FAILED   settings     1m 02s  The story did not play: 'dotnet test' finished with exit code 1. ...
    skipped  orders            —  not played: the STOP file asked the queue to stop
  queue      summary: C:\src\shop\tests\.cueline\cache\queue.json
  ```

  The same goes to `.cueline/cache/queue.json` (the last queue only: `startedAt`, `finishedAt`, the
  counts, and per film `slug`, `outcome`, `seconds`, `reason`), and each film made or failed keeps its
  last render beside its working files, which [`cueline describe`](configuration.md#asking-cueline-about-the-films-cueline-describe)
  hands back as `"lastRender"`. A single `cueline render <assembly> <slug>` keeps it too. **The exit
  code is 1 when any film failed**, 0 otherwise.

One story with none of the options above (`cueline render <assembly> <slug>`) is the single render it
always was. With `--isolated`, the whole queue is recorded in **one** Windows Sandbox, set up once —
see [Recording in Windows Sandbox](sandbox.md#a-queue-in-one-sandbox).


## Smooth motion: the frame rate and the smoothness check

A take is recorded at the film's own frame rate, `"encoding": { "fps": … }` (30 when it says nothing):
the browser's screencast (Playwright and Selenium) and the desktop recorder alike. Recorded at any other
rate, the cut would have to repeat or drop frames to make up the difference — 25 cut to 30 repeats every
sixth frame, and everything that moves jerks five times a second. `PlaywrightOptions.Fps`,
`SeleniumOptions.Fps` and `DesktopOptions.Fps` override it for one story.

The cut prints, for every take recorded from the browser, how well the browser kept up:

```
frames pl     take 0: 9120 from the browser at 30 fps · 0 dropped · 4511 repeated · longest gap 95 ms
```

Repeated places are the page standing still, and that is normal. A **longest gap** well over a frame
(33 ms at 30 fps) is a stall: the machine was too busy to paint, and the film shows it as a freeze.

After the cut, the finished film is read once more — small and grey, one decode, seconds for a film of
minutes — and every recorded stretch is judged (not the title card, the end slate or a spliced clip).
Only motion counts: a frame moved when part of the picture changed by more than the encoder's noise, so
a board that is only read has nothing to report. Two things are looked for:

- **frames repeated on a beat** — single repeats, evenly spaced, at least four in a row, in the middle
  of motion: a take recorded at another rate than `"encoding.fps"`. Record it again.
- **a freeze** — one picture held longer than 120 ms (and no longer than a second, which is the film
  resting on purpose) with motion running on both sides of it: the browser fell behind. Record it again
  on a less busy machine.

A film that is smooth says so:

```
smooth pl     no repeated frames in motion · 6120 of 14507 recorded frame(s) moving
```

One that is not is kept, with a `WARNING:` that names the moments. `--strict` (on `render` and `cut`)
fails it instead: the film is set aside as `<film>.rejected.mp4` in the run folder, like a film with the
clapperboard in it, and the command exits with 1.

## The AI-narration mark, and how to check a film

Unless its creator turns it off, a narrated film says, inside the MP4 itself, that its narration is
AI-generated, and names the engine and the voice: in the `comment` tag, and as `ai_generated=narration` in
the `keywords` tag. The film's description ends with the same in a sentence. The mark concerns the
narration only, never the whole film.

`"markAiNarration": false` in `cueline.json` turns off both the tags and the sentence; `cueline init` asks,
and left out the narration is marked. Disclosure may be a legal duty, e.g. under article 50 of the EU AI
Act. A film joined from others (`whats-new`) follows the same setting. A silent film gets neither. Anyone
can check a film:

```bash
ffprobe -show_format <film>.mp4
```

A film read by Cueline Voice also carries its audio watermark. `detect` reads audio, not MP4, so take the
sound out first:

```bash
ffmpeg -i <film>.mp4 -vn <film>.wav
cueline-voice.exe detect <film>.wav
```

A tool that re-encodes a film may drop its tags; check the file you publish.

## Before publishing: scan the film for secrets

The frame guard keeps other windows out and redaction hides what a story knows is private; the
scan is the second line of defence, reading the finished film the way a viewer will see it. The tool
itself keeps your folders off a filmed terminal: on screen, a path inside your profile is shown as
`%LOCALAPPDATA%\…`, `%APPDATA%\…` or `%USERPROFILE%\…`; output into a pipe or a file keeps the full
paths, so a script reading it still can.

```
cueline scan how-to-get-started             # every language's film of the story
cueline scan artifacts/films/how-to-get-started/en/how-to-get-started-en.mp4
```

```
scanned    ...\how-to-get-started-en.mp4
read       41 frame(s) with Windows OCR (en-US)
frame 00:42  visible e-mail address: ja…et (25 chars)  (sample 15, until 00:47)
frame 01:03  visible AWS access key: AK…LE (20 chars)  (sample 22)
frame 01:03  visible password: …e! (13 chars)  (sample 22)
found      3 thing(s) that should not be in a published film — look at those moments before publishing
```

Frames are taken at every scene change (ffmpeg's `select='gt(scene,0.1)'`) and at least every three
seconds, read with **Windows' built-in OCR** (`Windows.Media.Ocr` — nothing to download or install),
and each line is checked for e-mail addresses, JWT and bearer tokens, AWS, Azure, GitHub, Google and
Slack keys, private keys, a value after "password:" / "hasło:" / "token:", random-looking strings of
24 characters or more, `sk_` keys, a 32-character hex value after a key-like label, `…_API_KEY=`, `…_TOKEN=`
and `…_SECRET=` assignments, card numbers (Luhn check), IBANs (mod-97), PESEL and NIP (check digits), and
the account name in a path into someone's own folder (`C:\Users\<name>\…`, `/home/<name>/…`). A
value is never printed whole — only its length and, of a long one, the first and last two characters (only the last two of one with 8–15 characters; nothing of a shorter one, or of a PESEL or NIP). The same
thing seen for a minute is one line, from the moment it first showed. `cueline scan` exits 1 when it
finds something, so a publishing script can stop on it.

**After every render**, as a warning unless a project says otherwise:

```json
"encoding": { "secretScan": { "mode": "warn", "allow": ["demo@acme\\.io", "AKIAIOSFODNN7EXAMPLE"] } }
```

`"warn"` (the default) prints the report and keeps the film; `"fail"` sets the film aside as
`<name>.rejected.mp4` beside the recording and stops the render; `"off"` does not look.
`"allow"` lists regular expressions matched against the whole of a finding, case ignored — the demo
account's address, the fake key a film shows on purpose. Addresses at `example.com`, `example.org`,
`example.net` and the `.test`, `.example`, `.invalid` and `.localhost` domains are always allowed.

The render also reads what is published beside the film: the text of the subtitles, description,
chapters and guide (on any system) and the guide's pictures (Windows), including a `--frames-only` guide.
Under `"fail"` the files that showed something are deleted. The picture of a failed step (`failure.png`)
is read too, and only ever warns. Secrets are also replaced with `[hidden]` in `failure.json`, the console
and MCP answers: on the .NET side with the same patterns; the npm package hides passwords, keys, tokens,
e-mail addresses and the user name in home folder paths, but not card numbers, IBANs, PESEL or NIP.

**Reading pictures is Windows only.** On Linux and macOS the film and the guide pictures are not read:
the scan says `OCR scan unavailable on this OS`, which by itself is not a failure in any mode. The text
written beside the film is still checked, and under `"fail"` a finding there stops the render. Windows reads the languages whose OCR pack is installed — usually the
languages of your Windows; `cueline doctor` lists them (`ocr  Windows OCR reads en-US, pl`), and
another is added in Settings › Time & language › Language & region. **OCR misses things** — small or
styled text, a token half off screen — so a clean report means nothing was *read*, not that nothing
is there: the scan comes after the frame guard and redaction, never instead of them. It can also miss
text shown for under three seconds while the rest of the picture hardly changes, also just before a
closing card, whose last frame is the one read at the end.

