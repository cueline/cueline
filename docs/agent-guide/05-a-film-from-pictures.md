# 05 – A film from pictures

"Make a 9:16 promo from these two photos." That is a Cueline film with no application in it: every
step is a clip, an HTML scene Cueline films frame by frame. The pictures, the zoom, the captions, the
narration, the music and the closing card are all made by `cueline render` — no ffmpeg of your own,
no video editor. See [the rules for agents](README.md#rules-that-hold-everywhere): never write into
`.cueline/cache`, never fake a timeline.

## 1. The project

In an existing Cueline project, add a story. Otherwise make one, then build it as usual:

```
cueline init promo --yes --languages en
cd promo
cueline doctor
```

In `cueline.json`, set the picture upright and name the music:

```jsonc
{
  "languages": ["en"],
  "capture": { "width": 1080, "height": 1920 },
  "look": { "music": { "file": "theme.mp3", "volume": 0.25, "duckTo": 0.06 } }
}
```

Keep the `"voices"` that `init` wrote, and tell the person any caution it printed about a voice
([check before publishing](../narration.md#voices)). `"capture"` makes the film itself 1080×1920; leave
`"encoding.formats"` alone — its `vertical` version is made from a landscape film and fits clips whole over a blurred background,
not what you need here. Cueline ships no music: ask the person for a track they have the right to publish, or leave
`look.music` out.

## 2. The files

All in `.cueline/assets`: the person's photos, the music and one HTML page per scene.

`photo1.html` — a photo with a slow zoom and a caption:

```html
<!doctype html>
<meta charset="utf-8">
<style>
  html, body { margin: 0; width: 1080px; height: 1920px; overflow: hidden; background: #000; }
  img { width: 1080px; height: 1920px; object-fit: cover; animation: zoom 7s ease-in-out both; }
  p { position: absolute; left: 80px; right: 80px; bottom: 420px; margin: 0; padding: 32px;
      font: 600 64px/1.25 "Segoe UI", sans-serif; text-align: center; color: #fff;
      background: rgba(0, 0, 0, .65); border-radius: 24px; animation: in 600ms 300ms ease-out both; }
  @keyframes zoom { from { transform: scale(1); } to { transform: scale(1.12); } }
  @keyframes in   { from { opacity: 0; } to { opacity: 1; } }
</style>
<img src="photo1.jpg" alt="">
<p>A garden that waters itself</p>
```

`contact.html` — the closing card:

```html
<!doctype html>
<meta charset="utf-8">
<style>
  body { margin: 0; width: 1080px; height: 1920px; display: flex; flex-direction: column;
         align-items: center; justify-content: center; gap: 48px; background: #14161b; color: #f4f5f7;
         font: 56px/1.3 "Segoe UI", sans-serif; text-align: center; }
  h1 { margin: 0; font-size: 96px; }
  body > * { animation: in 600ms ease-out both; }
  @keyframes in { from { opacity: 0; } to { opacity: 1; } }
</style>
<h1>Example Gardens</h1>
<div>example.com</div>
<div>hello@example.com</div>
```

Use only the contact details the person gave. The motion follows
[02 – Scenes and animations](02-scenes-and-animations.md). The animation's length matches the step's
`length`; when the sentence runs longer, the clip holds its last frame, so make both long enough for
the sentence.

## 3. The story

Replace the skeleton's steps (keep its framework's attributes and usings):

```csharp
[CuelineStory(Slug = "promo", Title = "Example Gardens", Description = "A garden that waters itself.")]
public sealed class Promo : PlaywrightStoryTest
{
    protected override IEnumerable<Step> Story() =>
    [
        Step.Clip("photo1.html", length: TimeSpan.FromSeconds(7))
            .Cue("en", "Imagine a garden that waters itself."),

        Step.Clip("photo2.html", length: TimeSpan.FromSeconds(7))
            .Cue("en", "We design it, build it and look after it."),

        Step.Clip("contact.html", length: TimeSpan.FromSeconds(4))
            .Cue("en", "Write to us."),
    ];
}
```

For more languages, add them to `"languages"`, add a `.Cue` for each, and name the pages
`photo1-{lang}.html` in the step, with a file per language (`photo1-en.html`, `photo1-pl.html`).
In TypeScript the step is `Step.clip('photo1.html', 7)`.

## 4. Render

Check the layout of a page first:

```
cueline shoot .cueline/assets/photo1.html check.png --width 1080 --height 1920
```

Then build and render:

```
dotnet build
cueline render bin/Debug/net10.0/Promo.dll promo --strict
```

The assembly is named after the project file. The film is
`artifacts/films/promo/en/promo-en.mp4`. The captions are part of the pages; the narration's subtitles
are beside the film as `.vtt` and `.srt`, not burned in. Read the output to the end
([03 – Render and checks](03-render-and-checks.md)). When it cannot run, run `cueline doctor`, tell
the person what it says and ask.
