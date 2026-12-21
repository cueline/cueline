# Cueline.Desktop.MSTest

MSTest adapter for Cueline.Desktop.

A desktop story derives from `DesktopStoryTest` and plays as an MSTest test. Works with MSTest 4.

`Episode<TStory>()` plays another desktop story's steps on this story's application (its
`ArrangeAsync` first, off camera), and `IsEpisode` tells a story it is being played so. The episode's own
`Options` — `Launch` included — are ignored: the application is the host's.

See [recording a Windows desktop](https://github.com/cueline/cueline/blob/main/docs/desktop.md#recording-a-windows-desktop-the-light-and-the-frame-guard).
