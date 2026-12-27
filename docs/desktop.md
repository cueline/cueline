# Recording a Windows desktop: the light and the frame guard

A desktop story is filmed from the screen, not from inside the application, so two things a
browser gets for free need a window of their own.

**The light.** `"look": { "highlight": ... }` works on a desktop exactly as in a browser. With
`"dim"` (the default) everything but the control a step touches darkens — black at 45 %, a hole six
pixels larger than the control with rounded corners, fading in and gliding from one control to the
next over 260 ms, the numbers `look.js` uses in a page. `"outline"` draws the same red frame, holds it
and fades it, and lets it go the moment the control is clicked; `"none"` leaves only the pointer. The
light is a click-through window over the recorded picture, drawn only while filming (or photographing
the guide's stills) and never off camera.

**The outline's frame.** `"look": { "outline": { "color": "#0a84ff", "widthPx": 3, "holdMs": 1100,
"fadeMs": 380 } }` sets the frame `"outline"` draws — in a browser (Playwright, Selenium,
`@cueline/e2e`) and on a desktop alike: its colour (`#rrggbb` or `#rgb`), its width in pixels (1–40),
how long it holds and how long it takes to fade (0–60000 ms). Every field is optional; what is left
out stays as the frame has always been (red, 3 px, 1100 ms, 380 ms), and the colour follows
`brand.colors.accent` when one is declared. It is read while recording, so a line or a story may set
it (`[CuelineSetting("look.outline.holdMs", "2000")]`) but a variant may not. A click on the target
still takes the frame away at once.

**The frame guard.** The backdrop behind the application hides what lies under it; the guard watches
what comes over it. While a take is recorded, Cueline looks at the windows above the application —
at once whenever Windows reports a window shown or brought to the front, and every 100 ms besides —
and a window of another program that overlaps the picture stops the run:

```
Window 'Microsoft Teams' (ms-teams.exe) appeared over the recording at 00:12. The recording was
stopped and deleted, so none of it can reach a film. Close that window — or turn on Do Not
Disturb; 'cueline doctor' says whether it is on — and record again. ...
```

The moment is counted from the start of the take, as in `timeline.json`. Every recording of the run
is deleted and no timeline is written, so `cueline render` has nothing half-filmed to cut. A Windows
notification is named as one: `A notification ('New notification', ShellExperienceHost.exe) ...`.

What never counts: the application's own windows — menus, tooltips, dialogs, whichever of its
processes draws them, the processes it starts included — and every window of the story's own process
(Cueline's clapperboard, click ring and light, a board the story lays over the picture). Nor does
anything nobody can see: hidden, minimised, cloaked by Windows, fully transparent, a click-through
overlay, or beside the picture. Off camera nothing is counted, because that stretch is cut out — but
a window still there when the camera comes back is.

The taskbar is always on top, so a picture that reaches down to it has the taskbar in every frame:
that stops the take too, with a message saying to make the picture smaller or place it higher.

`"desktop": { "frameGuard": "warn" }` keeps recording instead, and `cueline render` names every
window, when it appeared and whether that was during a step or in a stretch cut out of the film.
`"off"` does not look.

**What a browser story does, a desktop story does too.** `cueline render --frames-only` photographs
each step for the guide (the frame guard watches it as it watches a film); `InsetSource.Element(() =>
element)` photographs a control for an inset; `Episode<TStory>()` and `IsEpisode` in `DesktopStoryTest`
(and `DesktopRun.PlayOn`) play another story's steps on this story's application — the episode's own
`Options`, `Launch` included, are ignored, and only its `ArrangeAsync` runs, off camera — and a step that
fails on a run `cueline` asked for leaves `failure.json` with `failure.png`. That picture is of the
recorded rectangle only, with the covers on, and it is not taken at all when the application's window
no longer fills the picture or a window of another program is over it, whatever the frame guard is set
to: the desktop is yours, and what else is on it is not the story's to photograph.

**Before recording**, `cueline doctor` checks what can spoil a desktop film (what it may not read, as inside
an AI assistant's sandbox, is a `WARNING — unknown` and the rest is still checked):

```
desktop          before recording a Windows application:
do not disturb   on — notifications will not pop up over the recording
notifiers        Microsoft Teams (ms-teams.exe) — their Windows notifications wait while Do Not Disturb is on; ...
recorders        no other screen recorder running
display          3440x1440 at 100 % (primary)
picture          1920x1080 fits on the primary display
scale            100 % on the primary display — as a desktop story records
```

All of these are warnings, never things to fix, and so is the scale unless the project asks otherwise (below). Do Not Disturb is read from the state the Windows
shell itself keeps (`WNF_SHEL_QUIETHOURS_ACTIVE_PROFILE_CHANGED`) — undocumented, so a value Cueline
does not expect is reported as `unknown`, never guessed; Windows' documented call says "accepts
notifications" even with Do Not Disturb on, so it is not used. Recorders are found by process name
(OBS, ShareX, Bandicam, Camtasia, Snagit, ScreenToGif, Loom, Xbox Game Bar); a screen shared in a
Teams call cannot be told from the outside. Cueline places, measures and records in physical pixels,
so a picture that does not fit on the part of the primary display the taskbar leaves free is a
warning.

**What the display's scale changes.** Not the film's size: `Cueline.Desktop` makes itself
per-monitor DPI aware, sizes the application's window in physical pixels and has ffmpeg record a
rectangle of exactly the capture's width and height (`"capture"`, rounded down to even numbers), so
every take has that many pixels at any scale. What the scale of the primary display — where the
window is placed — changes is how large the application draws itself inside that rectangle: at
150 % the same film shows larger text and controls, and less of the window, than at 100 %. Films of
one project recorded at different scales therefore do not match. For a project that films a desktop
application and records on this desktop, doctor names a scale other than 100 % as a problem:

```
scale            PROBLEM — the primary display, where a desktop story records, is scaled to 150 %: the film keeps the capture's size in pixels, but ...
                 run: set the primary display's scale to 100 % (Settings › System › Display › Scale) and render again, or record in Windows Sandbox, which has its own desktop: cueline render --isolated
```

and `cueline render` of a desktop story prints the same as a warning, with the fix, before anything is
said or recorded — and records as it always did. A project that wants every film at 100 % sets
`"desktop": { "requireScale100": true }`: then the render refuses to start at any other scale, and
doctor counts it among the things to sort out (its exit code is 1). Not for `--isolated` (or
`"isolation": "sandbox"`): the Sandbox has its own desktop.
Not for a browser story either: doctor shows the scale as information for a project that films no
desktop application (a desktop project is one whose project file names `Cueline.Desktop`, or whose
build carries `Cueline.Desktop.dll`). A
scale Windows does not report is said to be unknown and stops nothing.
