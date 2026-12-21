# Cueline.Desktop

Turn tests of Windows desktop applications into narrated tutorial videos.

Stories on Windows UI Automation, with the same cursor, light, narration and film as in the browser.
A frame guard stops the recording when another window covers the application. As in a browser,
`cueline render --frames-only` photographs each step for the guide, `InsetSource.Element(() => element)`
photographs a control for an inset (a whole screen, `InsetSource.Screen`, is Playwright's only), `DesktopRun.PlayOn` plays one story's steps on another's
application, and a failed step leaves `failure.json` with a picture of the application — none when
another program's window is over it. Install an adapter: `Cueline.Desktop.XUnit`,
`Cueline.Desktop.NUnit` or `Cueline.Desktop.MSTest`.

See [recording a Windows desktop](https://github.com/cueline/cueline/blob/main/docs/desktop.md#recording-a-windows-desktop-the-light-and-the-frame-guard).
