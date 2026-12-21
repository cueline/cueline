# Cueline.Desktop.NUnit

NUnit adapter for Cueline.Desktop.

A desktop story derives from `DesktopStoryTest` and plays as an NUnit test. Works with NUnit 4 and 5.

`Episode<TStory>()` plays another desktop story's steps on this story's application (its
`ArrangeAsync` first, off camera), and `IsEpisode` tells a story it is being played so. The episode's own
`Options` — `Launch` included — are ignored: the application is the host's.

See [recording a Windows desktop](https://github.com/cueline/cueline/blob/main/docs/desktop.md#recording-a-windows-desktop-the-light-and-the-frame-guard).
