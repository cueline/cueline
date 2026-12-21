# 02 – Scenes and animations that record smoothly

A scene is an HTML page with motion in it: a title board, a diagram whose lines light up, a slide
that builds point by point. Cueline films it in one of two ways, and the rules below come from how
those two work.

| | A clip: `Step.Clip("scene.html", length: TimeSpan.FromSeconds(4))` | A live scene: a page the story opens and drives |
|---|---|---|
| How it is filmed | frame by frame: every animation is paused and moved to the moment of each frame, the page's clock (timers, `requestAnimationFrame`, `Date`) advanced one frame at a time | recorded like any page: Chromium's screencast, in real time, at `"encoding.fps"` |
| Time | virtual: the same page makes the same video on any machine | real: a page that is heavy to draw drops behind and freezes |
| Interaction | none; narrated like `Step.Still()` | the camera can point and click, steps move it on (`window.stage(n)`) |
| Checked by | — (a spliced clip is not a recording) | the smoothness check after the cut |

A clip is the safer choice for anything that only plays. A live scene is for a board the story
interacts with, or one that is part of a recorded take. Write both by the same rules and either way
works.

## The rules

### 1. Animate only `transform` and `opacity`

They are drawn by the compositor, so they move on every frame even while the page lays something
out. `width`, `height`, `top`, `left`, `margin`, `padding`, `font-size` relayout the page on every
frame; on a busy page the frame is late, and the recording shows it as a freeze.

```css
/* Bad: width relayouts every frame */
.bar      { width: 0;     transition: width 1.4s cubic-bezier(.2,.7,.2,1); }
.bar.on   { width: 640px; }

/* Good: the same bar, grown by a transform */
.bar      { width: 640px; transform: scaleX(0); transform-origin: left center;
            transition: transform 1.4s cubic-bezier(.2,.7,.2,1); }
.bar.on   { transform: scaleX(1); }
```

Moving something: `transform: translate(…)`, not `left`/`top`. Appearing: `opacity`, not `display`
or `visibility` toggled in steps.

### 2. CSS or the Web Animations API — no SVG SMIL

Use CSS transitions and `@keyframes`, or `element.animate(…)`. Do not use SVG `<animate>`,
`<animateMotion>` or `<animateTransform>`: SMIL is computed on the main thread every frame, and it is
not among `document.getAnimations()`, which is what Cueline pauses and moves frame by frame in a clip,
so in a clip it runs on its own clock. To move a dot along a path, take points along it once and
animate a transform through them:

```js
// Bad: <circle r="7"><animateMotion dur="2s" repeatCount="indefinite" path="…"/></circle>

// Good: an HTML dot moved by a transform, through points taken along the SVG line
const len = line.getTotalLength(), steps = Math.max(24, Math.ceil(len / 8)), frames = [];
for (let k = 0; k <= steps; k++) {
  const p = line.getPointAtLength(len * k / steps);
  frames.push({ transform: `translate(${p.x}px, ${p.y}px)` });
}
dot.animate(frames, { duration: 2000, iterations: Infinity, easing: "linear" });
```

Do not drive motion from `setInterval` or a `requestAnimationFrame` loop that writes styles: that is
main-thread work on every frame. If a script must decide when something moves, let it add a class or
call `animate()`, and let the browser run the motion.

### 3. Times on the frame grid

The film has `"encoding.fps"` frames a second (30 unless `cueline.json` says otherwise). A clip is
photographed exactly at frame *i* × (1000 / fps) ms, so durations and delays that are whole frames
start and end on a frame, and nothing is caught a third of the way through its first step.

| `encoding.fps` | One frame | Durations that are whole frames |
|---|---|---|
| 24 | 41.67 ms | 125, 250, 500, 1000 ms (every 125 ms = 3 frames) |
| 25 | 40 ms | 120, 200, 400, 600, 1000 ms (every 40 ms) |
| 30 | 33.33 ms | 100, 200, 300, 500, 1000 ms (every 100 ms = 3 frames) |
| 50 | 20 ms | 100, 200, 300, 500 ms (every 20 ms) |
| 60 | 16.67 ms | 50, 100, 200, 500 ms (every 50 ms = 3 frames) |

At 30 fps prefer `300ms` over `350ms`, `1.2s` over `1.25s`; a stagger of `100ms` over `80ms`.

### 4. Motion lasts several frames

A move of one to three frames reads as a jump, not motion. Give a move at least 6 frames (200 ms at
30 fps), a move across the screen 9–15 (300–500 ms) or more. Pauses held on purpose between moves are
fine at any length; the check does not count a still picture as a fault.

### 5. Ease

Ease in and out (`ease`, `ease-out`, `cubic-bezier(.2,.7,.2,1)`); keep `linear` for continuous loops
such as a light travelling a line. An eased start and end hide a frame's difference far better than
a linear stop.

### 6. Nothing heavy in motion

- No `filter` (`blur()`, `drop-shadow()`), `backdrop-filter` or large `box-shadow` on an element that
  moves or while it moves; each frame repaints them. A shadow can sit on a still parent, or fade in by
  `opacity` once the element has arrived.
- No large image decoded while something moves: a picture shown for the first time mid-motion is
  decoded then, and the frame waits.
- `will-change: transform` only on the few elements that really move, and only for as long as needed.
  Each one is a layer of its own in memory; on every element it makes things slower, not faster.
- One animation per element at a time. To move and fade, animate both in one transition or one
  `@keyframes`, or put the fade on a wrapper — not two animations fighting over `transform`.

### 7. Load everything before the scene is shown

Opening a scene in the middle of a recording is the moment it most often freezes: fonts, pictures and
videos load and decode while the camera is already rolling. Freezes of about a quarter of a second at
scene changes were measured in Cueline's own films. Before the first motion:

- wait for `document.fonts.ready`;
- `await img.decode()` every picture the scene shows (or load them before the scene appears);
- give a `<video>` `preload="auto"` and start it only once it can play;
- say when the scene is ready, and have the page object wait for it — for example, the scene sets
  `document.body.dataset.ready = "true"` and the page object waits for that before the step goes on.

```js
await document.fonts.ready;
await Promise.all([...document.images].map(i => i.decode().catch(() => {})));
document.body.dataset.ready = "true";   // the page object waits for this
```

A clip waits for the page to load and for its fonts before the first frame; images that arrive
later still pop in, so preload them in a clip too.

## How to check

**A clip**: the smoothness check does not judge it (it is spliced in, not recorded), and it cannot
stall, since time waits for every frame. Check its layout with one picture —
`cueline shoot .cueline/assets/scene.html out.png --width 1920 --height 1080` — and watch the finished
film for timing.

**A live scene**: render, and read the lines the cut prints for each language.

```
frames pl     take 0: 9120 from the browser at 30 fps · 0 dropped · 4511 repeated · longest gap 95 ms
smooth pl     no repeated frames in motion · 6120 of 14507 recorded frame(s) moving
```

- `frames`: how well the browser kept up. Repeats are the page standing still — normal. A **longest
  gap** well over one frame (33 ms at 30 fps) is a stall: something on the page was heavy to draw.
- `smooth`: after the cut the film is read again for **frames repeated on a beat** in the middle of
  motion (a take recorded at another rate than `"encoding.fps"`: record it again) and for **a
  freeze**, one picture held 120 ms to 1 s with motion on both sides (the browser fell behind:
  lighten the scene by the rules above, or record on a less busy machine). Either is printed as
  `WARNING: … does not run smoothly …` with the moments, and the film is kept.
- `--strict` on `render` or `cut` fails such a film instead: it is set aside as
  `<film>.rejected.mp4` in the run folder and the command exits with 1. Use it before publishing and
  in a queue, so a jerky film never reaches `artifacts/films`.

The frame rate of one story can be overridden with `PlaywrightOptions.Fps`, `SeleniumOptions.Fps` or
`DesktopOptions.Fps`; the take is then recorded at that rate. Leave it alone unless you change
`"encoding.fps"` too.

## A checklist for a new scene

1. Motion only on `transform` and `opacity`; no SMIL; no style-writing timers.
2. Durations and delays whole frames at `"encoding.fps"`; no move shorter than 6 frames.
3. Eased moves; `linear` only for loops.
4. No filter, blur or big shadow in motion; `will-change` on the movers only.
5. Fonts, images and videos loaded and decoded before the first motion; a ready flag the page object
   waits for.
6. Rendered once; `smooth …` printed, no `WARNING:`; `--strict` for the film that is published.
