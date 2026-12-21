# Vertical and square versions for social media

From the same recording, a version for a phone held upright (Reels, Shorts, TikTok) and a square one
(LinkedIn) — with a camera that follows the action and the subtitles burned into the picture, because a
feed plays without sound:

```jsonc
// cueline.json
"encoding": { "formats": ["vertical", "square"] }
```

```
cueline render bin/Debug/net10.0/MyApp.Tests.dll how-to-add-a-customer --formats vertical,square
```

```
film en     00:24 · 1 take(s) · 1 segment(s) · 9 clip(s) · 9 frame(s) → artifacts/…/en
vertical en    1080x1920 · subtitles burned in → artifacts/…/en/how-to-add-a-customer-en.vertical.mp4
square   en    1080x1080 · subtitles burned in → artifacts/…/en/how-to-add-a-customer-en.square.mp4
```

Off unless asked for: each version is one more encode of every film. `--formats` (on `render` and `cut`)
wins over `cueline.json` for one run; `--formats none` makes none. Beside every film, versions or not,
`<story>-<language>.srt` holds the subtitles as SubRip — LinkedIn takes SubRip and refuses WebVTT — cut
into pieces of at most two lines of 42 characters.

**The camera** is a window of the version's shape (608×1080 of a 1920×1080 film for the vertical one,
1080×1080 for the square) that follows what every step touched — the boxes the page objects wrote down
when the story ran, the same ones a close-up is framed on. Nothing watches the picture: the path is
worked out from the timeline, so it is the same on every machine. It sets off half a second before a step
begins, so the element is in frame before the cursor gets there; it does not move for a target already
comfortably in view; and it glides on a critically damped spring — no jolt, no overshoot — settling in
about 0.7 s. At a cut in the film it jumps instead. A step that touched two things too far apart to frame
together is followed from one to the other. The window is moved by `sendcmd` commands ffmpeg reads as
the film plays, one line per frame it moves, so a long film needs no giant expression.

What each part of the film becomes:

| In the film | In the vertical and square versions |
|---|---|
| The recording | seen through the camera's window, which follows the action |
| A close-up (`.CloseUp()`) | followed inside the close-up, which is what the film shows |
| The title card, the end slate, a clip, an agenda | fitted whole over a blurred, darkened copy of itself — a slide cut to a third of its width loses its words |
| An inset | the camera turns to it while it shows, when it fits in the window (the default `size: 0.3` does); one too wide is fitted whole with the film round it |
| The narration, chapters | the film's own, unchanged |

The subtitles are large white type on a dark box: 64 px in the vertical version, a fifth of the height
up — above the caption, buttons and progress bar the platforms lay over the bottom — and 52 px in the
square one. They need an ffmpeg built with libass (its `subtitles` filter): the gyan.dev full build that
`cueline install ffmpeg` installs on Windows, Homebrew's, and Debian's and Ubuntu's all have it;
`cueline doctor` says so when a project asks for formats, and `render` stops before encoding when it is
missing. A 1920×1080 recording gives the sharpest vertical version — the window is a third of its width.
The versions are encoded with the film's own `encoding` settings, `args` included — so `args` that set a
size or a filter (`-s`, `-vf`, `-aspect`) do not belong there when a project makes versions.
