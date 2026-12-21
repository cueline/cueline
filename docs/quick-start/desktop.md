# Quick start: a Windows desktop application in C#

Stories that drive a Windows program through UI Automation, filmed from the screen, in a new test
project on xUnit v3, NUnit or MSTest. You need Windows and the .NET 10 SDK, and the program to film —
here `C:\Tools\MyApp.exe`.

Once per machine, the `cueline` tool:

```
dotnet tool install -g Cueline.Cli
```

A desktop film is recorded from the real screen: while it records, leave the mouse and keyboard alone,
and keep other windows (notifications included) from opening over the application; a window that does
stops the take ([the frame guard](../desktop.md)).

## xUnit v3

```
cueline init my-tutorials --target desktop --start C:\Tools\MyApp.exe --yes
cd my-tutorials
dotnet build
cueline install ffmpeg        # once per machine; it records the window
cueline install piper         # the free voice, no account
cueline doctor
cueline render bin/Debug/net10.0-windows/MyTutorials.dll how-to-get-started
```

`cueline init` writes a `net10.0-windows` project on `Cueline.Desktop.XUnit`. There is no browser to
install. The story is `Stories/HowToGetStarted.cs`, a first step to build on; the window, with a method
to add for each thing a person does, is `Pages/MainWindow.cs`:

```csharp
using Cueline;
using Cueline.Desktop;
using Cueline.Desktop.XUnit;

public sealed class HowToGetStarted : DesktopStoryTest
{
    protected override DesktopOptions Options => new() { Launch = "C:\\Tools\\MyApp.exe" };

    protected override IEnumerable<Step> Story() =>
    [
        Step.Still()
            .Chapter("en", "How to get started")
            .Cue("en", "This is the application the story is about."),
    ];
}
```

Without `--start`, `Options` is `new()` and a comment says to set `Launch`. When the program hands over
to another process, name that one too: `ProcessName = "MyApp"`.

## NUnit

```
cueline init my-tutorials --target desktop --framework nunit --start C:\Tools\MyApp.exe --yes
cd my-tutorials
dotnet build
cueline install ffmpeg
cueline install piper
cueline doctor
cueline render bin/Debug/net10.0-windows/MyTutorials.dll how-to-get-started
```

The project is on NUnit and `Cueline.Desktop.NUnit`; the story carries `[TestFixture]`:

```csharp
using Cueline;
using Cueline.Desktop;
using Cueline.Desktop.NUnit;

using NUnit.Framework;

[TestFixture]
public sealed class HowToGetStarted : DesktopStoryTest
{
    // the same Options and Story() as on xUnit
}
```

## MSTest

```
cueline init my-tutorials --target desktop --framework mstest --start C:\Tools\MyApp.exe --yes
cd my-tutorials
dotnet build
cueline install ffmpeg
cueline install piper
cueline doctor
cueline render bin/Debug/net10.0-windows/MyTutorials.dll how-to-get-started
```

The project is on MSTest and `Cueline.Desktop.MSTest`; the story carries `[TestClass]`:

```csharp
using Cueline;
using Cueline.Desktop;
using Cueline.Desktop.MSTest;

using Microsoft.VisualStudio.TestTools.UnitTesting;

[TestClass]
public sealed class HowToGetStarted : DesktopStoryTest
{
    // the same Options and Story() as on xUnit
}
```

## Then

- Another program: set `Options.Launch` in the story, and add to `Pages/MainWindow.cs` a method for
  each thing a person does.
- The light, the frame guard and the display's scale: [Recording a Windows desktop](../desktop.md).
- Nothing of yours in the frame, and your mouse stays yours: record in
  [Windows Sandbox](../sandbox.md) with `cueline render --isolated`.
