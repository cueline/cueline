# Quick start: Selenium in C#

Stories on `Selenium.WebDriver`, in a new test project on xUnit v3, NUnit or MSTest, with no Playwright
at all. You need the .NET 10 SDK and Chrome (Edge needs a `SeleniumOptions.Driver` of your own): Selenium starts the browser on the machine, and
Selenium Manager fetches its driver on the first run, so there is no browser to install.

Once per machine, the `cueline` tool:

```
dotnet tool install -g Cueline.Cli
```

## xUnit v3

```
cueline init my-tutorials --driver selenium --start https://localhost:5001 --yes   # your application's address
cd my-tutorials
dotnet build
cueline install ffmpeg        # once per machine
cueline install piper         # the free voice, no account
cueline doctor                # says whether Chrome is there, and what else is missing
cueline render bin/Debug/net10.0/MyTutorials.dll how-to-get-started
```

`cueline init` writes an xUnit v3 project on `Cueline.Selenium.XUnit`. The story is
`Stories/HowToGetStarted.cs`; the page it films, `Pages/StartPage.cs`, finds things with `By`. The story
begins at `"url"` in `cueline.json` — the address given with `--start`; without it the line is written
commented out, to set before the first film:

```csharp
using Cueline;
using Cueline.Selenium;
using Cueline.Selenium.XUnit;

public sealed class HowToGetStarted : SeleniumStoryTest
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

## NUnit

```
cueline init my-tutorials --driver selenium --framework nunit --start https://localhost:5001 --yes
cd my-tutorials
dotnet build
cueline install ffmpeg
cueline install piper
cueline doctor
cueline render bin/Debug/net10.0/MyTutorials.dll how-to-get-started
```

The project is on NUnit and `Cueline.Selenium.NUnit`; the story carries `[TestFixture]`:

```csharp
using Cueline;
using Cueline.Selenium;
using Cueline.Selenium.NUnit;

using NUnit.Framework;

[TestFixture]
public sealed class HowToGetStarted : SeleniumStoryTest
{
    // the same Start and Story() as on xUnit
}
```

## MSTest

```
cueline init my-tutorials --driver selenium --framework mstest --start https://localhost:5001 --yes
cd my-tutorials
dotnet build
cueline install ffmpeg
cueline install piper
cueline doctor
cueline render bin/Debug/net10.0/MyTutorials.dll how-to-get-started
```

The project is on MSTest and `Cueline.Selenium.MSTest`; the story carries `[TestClass]`:

```csharp
using Cueline;
using Cueline.Selenium;
using Cueline.Selenium.MSTest;

using Microsoft.VisualStudio.TestTools.UnitTesting;

[TestClass]
public sealed class HowToGetStarted : SeleniumStoryTest
{
    // the same Start and Story() as on xUnit
}
```

## Then

- A film is recorded from the browser's own frames, headless, never from the screen.
- What a Selenium story does the same as a Playwright one, and the details: [Selenium WebDriver](../selenium.md).
- Add to the page object a method for each thing a person does, and a step for each to the story:
  [The camera: page objects](../camera.md).
