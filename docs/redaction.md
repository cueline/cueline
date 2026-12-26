# Covering data in the frame

A film recorded on near-real data can be published once what must not be seen is covered.
Covering is deterministic — nothing reads the picture: what a step or `cueline.json` names is
covered, where the picture is drawn, before anything is recorded. The film, the guide's stills and
every inset show the cover and never hold what was under it.

```csharp
Step.Do(() => Profile.OpenAsync())
    .Cue("en", "Your profile shows the address we write to.")
    .Redact(() => Profile.Email)                      // what a locator finds
    .Redact(Redaction.Selector("[data-secret]"))      // anything matching a CSS selector
    .Redact(Redaction.Text("token")),                 // any text that looks like a token
```

```json
"look": {
  "redact": {
    "selectors": [".account-number"],
    "patterns": ["email", "INV-[0-9]{6}"],
    "style": "box",
    "color": "#111111"
  }
}
```

- **Patterns** are a preset — `email`, `token` (a JSON Web Token, or 32 or more key characters),
  `iban`, `card` — or a regular expression; they are matched in the page's text, in field values, in
  the `placeholder` an empty field shows and in the option a `<select>` shows (every option, when the
  list shows them all at once): the whole field or list is covered.
- **Selectors and patterns** are covered before the page paints them: the page watches for them
  itself (see the limits below). **An element found by a locator** is found by Playwright, again every 40 ms, at the
  start of every step and before every picture; data that must not show for one frame is better
  named by a selector or a pattern. On Selenium the element is named by a `By` —
  `.Redact(() => By.Id("email"))` — and found by Selenium the same way; everything else is the same.
- A step's cover holds **from that step to the end of the story**, across new takes. A part played
  off camera covers what it covers on camera.
- `"style": "blur"` keeps the shape and loses the content; `"box"` (the default) is a solid block.
- **On a desktop**, `Redaction.AutomationId("Iban")`, `.Redact(() => element)`,
  `Redaction.Rectangle(x, y, w, h)` and `"automationIds"` in `look.redact` are covered by a
  click-through window over the picture that follows the control — always a solid block. The frame
  guard knows it as Cueline's own.
- Elements inside open shadow roots are covered too; a selector is matched within one root, so it
  cannot reach from the page into a component (`#host #secret`). A selector the page cannot read covers
  nothing: the render warns, naming it and the step or setting it came from.
- On Selenium, if the story is switched into a frame that itself sits in a shadow root when a cover is
  asked for, the frames already loaded are not reached.
- **Frames.** Covers live in every frame of the page too. A frame whose `sandbox` attribute lacks
  `allow-scripts` (an empty `sandbox` attribute included) runs no script, so nothing inside it can be found: while
  anything is being covered, such a frame is **covered whole**, from the first frame, and the render
  warns, naming it (`WARNING: redaction en: the frame iframe[src="https://ads.example/slot"] is
  sandboxed without "allow-scripts", so nothing inside it could be covered: it was covered whole.`).
  Give the frame `allow-scripts` if its content is meant to be seen. On Selenium, a frame the covers
  should reach and did not (Chrome started with site isolation by a driver of your own) stops the run,
  checked before every picture and at the end, unless a redaction selector already covers the frame;
  the reason is in `failure.json` and in what `cueline render` prints. A check that could not be made
  (a dialog open, a frame replaced meanwhile) is a warning.
- **Popups.** A cover follows its data into a modal `<dialog>`, a popover, a full-screen element or
  a layer with a `z-index` at Cueline's own or above: the covers are then raised into the browser's
  top layer, and while they are there they are drawn over the cursor and the spotlight too. A
  `Redaction.Rectangle` is always on top. This needs a browser with the popover API; in an older one
  the data in a popup is **not** covered.
- **A pattern** is matched in one piece of text, and across the inline elements and `<br>` of one
  block (`john@<b>example.com</b>`). Text split across separate blocks, table cells or flex and grid
  items, broken by spaces or line breaks in the source, drawn by CSS (`::before`), on a canvas or in
  an image is not found — cover its element with a selector.
- **Moments a cover can be late**, by about one frame: a field's value set by the page's script
  without any change to the document, content moved by smooth scrolling or a CSS animation the
  browser runs on its own, and a page that rewrites itself many times within one frame.
- **Zoom.** Browser zoom, the device scale factor and CSS `zoom` or `transform` on the root element
  are accounted for. Browsers that report unzoomed positions for content under CSS `zoom` (Chromium
  before 128, older WebKit and Firefox) can shift a cover; check the film.
- Not covered: closed shadow roots, and the open option list of a `<select>`, which the browser draws
  itself. Rectangles are in the page's CSS pixels.
- **Text overflowing its element.** A cover found by a selector or a field is the element's box; text
  that overflows the box (`overflow: visible`, a long word in a narrow cell) shows beyond the cover.
  Clip it, or cover a larger element.
- **Rotated or skewed content.** A cover is an upright rectangle around what it covers, so on a page or
  element turned by a CSS `transform` it is a little larger than its data and slightly off at the edges.
  Check the film.
- **A `By` element on the main page, on Selenium.** While the story is inside a frame, an element named
  by a `By` that the main page draws again is found only when the story leaves the frame or before the
  next picture (a guide still, an inset, `failure.png`), so until then the film can show it uncovered.
- **A frame unsandboxed after loading.** A page that removes a frame's `sandbox` attribute after the frame
  has loaded leaves it without scripts until it loads again, but it is no longer covered whole, so what
  it shows is filmed.
- **A frame sandboxed by its response header.** A frame sandboxed by a `Content-Security-Policy: sandbox`
  header without `allow-scripts` is not recognised, so it is not covered whole and its content is filmed.
  Cover the `<iframe>` itself with a selector.
- **A panel of your own laid over the page** (with `PlaywrightOptions.InitScript` or
  `SeleniumOptions.InitScript`, say) with a `z-index` near the top of the range, or in the top layer,
  hides what is beneath it, covers included.
- Off by default. A plain test run covers nothing, like it draws no cursor. The render report says
  how much was covered — `redacted en     7 place(s) covered` — and warns when covering was asked for
  and nothing turned up, which is how a renamed field leaks.

**Redaction covers the picture, not words.** Narration, subtitles, titles and the lexicon are not
redacted, and a cloud voice (`azure`, `elevenlabs`, `google`, `openai`) is sent the narration text.

On a desktop, a control that is named and never found does not stop the recording: the render warns, naming
it, and it is **not** covered. A control that UI Automation loses for a moment has no block until it is
found again, so for that moment what it shows can be filmed.

As a second line of defence, every render also
[scans the finished film for secrets](render.md#before-publishing-scan-the-film-for-secrets).
