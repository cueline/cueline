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
  `iban`, `card` — or a regular expression; they are matched in the page's text and in field values.
- **Selectors and patterns** are covered in the very frame the page paints them: the page watches for
  them itself. **An element found by a locator** is found by Playwright, again every 40 ms, at the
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
- Not covered yet: text inside shadow roots, inside an `<iframe>` already loaded when the cover is
  asked for, and anything in the browser's top layer (a `<dialog>` opened with `showModal()`, a
  popover, full screen) — cover those with `Redaction.Rectangle`. Rectangles are in the page's CSS
  pixels.
- **A panel of your own laid over the page** (with `PlaywrightOptions.InitScript` or
  `SeleniumOptions.InitScript`, say) has to stay below Cueline's layers: with a `z-index` near the top
  of the range it hides the cover, and the film shows what the report says was covered.
- Off by default. A plain test run covers nothing, like it draws no cursor. The render report says
  how much was covered — `redacted en     7 place(s) covered` — and warns when covering was asked for
  and nothing turned up, which is how a renamed field leaks.
