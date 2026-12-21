# Cueline.Playwright.XUnit

xUnit v3 adapter for [Cueline](https://github.com/cueline/cueline). A story derives from
`PlaywrightStoryTest`. The browser opens and closes through `IAsyncLifetime`, and the story plays as the
inherited `[Fact]`. The story class has to be `public`: xUnit runs nothing else, and `cueline`
refuses a story that is not.

Works with xunit.v3 3.x and 4.x on `net10.0`. Desktop stories have their own adapter,
`Cueline.Desktop.XUnit`, and Selenium stories `Cueline.Selenium.XUnit`.

## Test runner

`cueline render` plays one story at a time through the project's own test runner, and works out
which runner that is from the built assembly. Both kinds of xUnit v3 project work.

### VSTest (`xunit.v3.mtp-off`) — what `cueline init` writes

```xml
<ItemGroup>
  <PackageReference Include="xunit.v3.mtp-off" Version="4.0.4" />
  <PackageReference Include="xunit.runner.visualstudio" Version="4.0.2" />
  <PackageReference Include="Microsoft.NET.Test.Sdk" Version="18.13.0" />
  <PackageReference Include="Cueline.Playwright.XUnit" Version="..." />
</ItemGroup>
```

`cueline render` runs `dotnet test <assembly> --filter FullyQualifiedName~<story>`, as it always has.
A plain `dotnet test` runs such a project with no `global.json`, so it works inside any repository,
whatever that repository's own `global.json` says. Projects on xunit.v3 3.x with
`xunit.runner.visualstudio` and `Microsoft.NET.Test.Sdk` work this way too, and so do the examples and
tests in this repository.

### Microsoft.Testing.Platform (plain `xunit.v3` 4.x) — opting in

To move a story project onto the platform, replace the three packages with plain `xunit.v3` and make
the project an executable:

```xml
<PropertyGroup>
  <OutputType>Exe</OutputType>
</PropertyGroup>

<ItemGroup>
  <PackageReference Include="xunit.v3" Version="4.0.4" />
  <PackageReference Include="Cueline.Playwright.XUnit" Version="..." />
</ItemGroup>
```

The build marks such a project as a Microsoft.Testing.Platform application, and `cueline render`
runs it directly, in its output folder: `dotnet <assembly> -class <story> -failSkips`. A project
built with `UseMicrosoftTestingPlatformRunner` refuses xUnit's own command line; render then asks
again with the platform's (`--filter-class <story>`). The refusal runs nothing, and its output is
not shown. MSTest and NUnit projects with their platform runner switched on are run the same way,
with `--filter FullyQualifiedName~<story>.`.

For `dotnet test` itself, the .NET 10 SDK runs a platform application only when the `global.json`
that applies to the folder says so:

```json
{
  "test": {
    "runner": "Microsoft.Testing.Platform"
  }
}
```

That setting is all or nothing: with it, `dotnet test` refuses every VSTest project under that
`global.json` ("All projects must use that test runner"). Move a whole folder tree at once, or keep
the platform projects out of reach of VSTest ones.

### When a story does not run

A filter that matches nothing is a success to a test runner. `cueline render` therefore clears what
the story's previous run left behind before it plays, and stops with "The story did not play" when
the runner finished cleanly but the story wrote nothing — instead of cutting the old recording.

### Running stories side by side

xUnit runs test classes in parallel by default. In a plain `dotnet test` each browser story then
opens its own browser at the same time, which is fine only when the stories share nothing else.
Stories that sign in to the same account or reset the same data need
`"parallelizeTestCollections": false` in the project's `xunit.runner.json`. Desktop stories
(`Cueline.Desktop.XUnit`) never run side by side.
