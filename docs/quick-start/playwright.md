# Quick start: Playwright in C#

Stories on `Microsoft.Playwright`, in a new test project on xUnit v3, NUnit or MSTest. You need the
.NET 10 SDK, on Windows, macOS or Linux.

Once per machine, the `cueline` tool:

```
dotnet tool install -g Cueline.Cli
```

## xUnit v3

```
cueline init my-tutorials --start https://localhost:5001 --yes   # your application's address
cd my-tutorials
dotnet build
cueline install ffmpeg        # once per machine
cueline install browsers      # once per Playwright version
cueline install piper         # the free voice, no account
cueline doctor                # what is still missing, and the command that fixes it
cueline render bin/Debug/net10.0/MyTutorials.dll how-to-get-started
```

`cueline init` writes an xUnit v3 project on `Cueline.Playwright.XUnit`; run with nothing but a folder, at a keyboard, it asks a few questions first, each with a suggestion. The story is
`Stories/HowToGetStarted.cs`, the page it films `Pages/StartPage.cs`. The story begins at `"url"` in
`cueline.json` — the address given with `--start`; without it the line is written commented out, to set
before the first film:

```csharp
using Cueline;
using Cueline.Playwright;
using Cueline.Playwright.XUnit;

public sealed class HowToGetStarted : PlaywrightStoryTest
{
    private StartPage Start => new(Stage);

    protected override IEnumerable<Step> Story() =>
    [
        Step.Still()
            .Chapter("en", "How to get started")
            .Cue("en", "This is the page the story is about."),

        Step.Do(() => Start.ExpectReadyAsync())
            .Cue("en", "Each step does one thing, with one sentence over it."),
    ];
}
```

xUnit finds the test the class inherits: no attribute.

## NUnit

```
cueline init my-tutorials --framework nunit --start https://localhost:5001 --yes
cd my-tutorials
dotnet build
cueline install ffmpeg
cueline install browsers
cueline install piper
cueline doctor
cueline render bin/Debug/net10.0/MyTutorials.dll how-to-get-started
```

The project is on NUnit and `Cueline.Playwright.NUnit`. The story is the same, with NUnit's
`[TestFixture]` on the class: NUnit does not pick up a class whose only test is inherited from another
assembly without it.

```csharp
using Cueline;
using Cueline.Playwright;
using Cueline.Playwright.NUnit;

using NUnit.Framework;

[TestFixture]
public sealed class HowToGetStarted : PlaywrightStoryTest
{
    // the same Start and Story() as on xUnit
}
```

## MSTest

```
cueline init my-tutorials --framework mstest --start https://localhost:5001 --yes
cd my-tutorials
dotnet build
cueline install ffmpeg
cueline install browsers
cueline install piper
cueline doctor
cueline render bin/Debug/net10.0/MyTutorials.dll how-to-get-started
```

The project is on MSTest and `Cueline.Playwright.MSTest`, and the story carries MSTest's `[TestClass]`,
for the same reason as NUnit's attribute:

```csharp
using Cueline;
using Cueline.Playwright;
using Cueline.Playwright.MSTest;

using Microsoft.VisualStudio.TestTools.UnitTesting;

[TestClass]
public sealed class HowToGetStarted : PlaywrightStoryTest
{
    // the same Start and Story() as on xUnit
}
```

## Then

- `dotnet test` plays the story as an ordinary test, filming nothing.
- Add to the page object a method for each thing a person does, and a step for each to the story:
  [The camera: page objects](../camera.md).
- Languages, voices, the look and the picture are in `cueline.json`:
  [Configuration](../configuration.md), [every key](https://cueline.maybesolutions.com/docs/cueline-json/).
- Everything about the first project: [Getting started](../getting-started.md).
