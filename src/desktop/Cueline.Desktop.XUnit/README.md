# Cueline.Desktop.XUnit

xUnit v3 adapter for [Cueline.Desktop](https://github.com/cueline/cueline). A desktop story
derives from `DesktopStoryTest`. The application opens and closes through `IAsyncLifetime`, and the story
plays as the inherited `[Fact]`.

While a story is filmed, the control each step touches is lit as `look.highlight` says, and a
window of another program that comes up over the picture stops the run and deletes the recording —
see [the frame guard](https://github.com/cueline/cueline/blob/main/docs/desktop.md#recording-a-windows-desktop-the-light-and-the-frame-guard)
and `"desktop": { "frameGuard": ... }`.

Data that must not reach the film is covered with `.Redact(Redaction.AutomationId("Iban"))`,
`.Redact(() => element)` or `.Redact(Redaction.Rectangle(x, y, width, height))` on a step, or
`"look": { "redact": { "automationIds": [...] } }` for every film: a click-through block follows the
control while it is recorded. See [covering data in the frame](https://github.com/cueline/cueline/blob/main/docs/redaction.md#covering-data-in-the-frame).

`Episode<TStory>()` plays another desktop story's steps on this story's application (its
`ArrangeAsync` first, off camera), and `IsEpisode` tells a story it is being played so. The episode's own
`Options` — `Launch` included — are ignored: the application is the host's.

Desktop stories never run side by side: there is one screen and one pointer. Every `DesktopStoryTest`
belongs to one xUnit collection, which xUnit plays one class at a time, and opening the application
waits until no other desktop story in the process is open. Browser tests in the same project may
still run beside it; they use a headless browser and touch neither.

Works with xunit.v3 3.x and 4.x on `net10.0-windows`, on VSTest (`xunit.v3.mtp-off`) or on
Microsoft.Testing.Platform (plain `xunit.v3`): `cueline render` plays both. See
[the note on test runners](https://github.com/cueline/cueline/blob/main/src/playwright/Cueline.Playwright.XUnit/README.md#test-runner).
