# Cueline.Playwright

Turn Playwright tests into narrated tutorial videos.

A story is a test: steps, each with a sentence to say. `cueline render` plays it in a browser
through Microsoft.Playwright and makes a narrated film, subtitles and a step-by-step guide from it.
When the application changes, the story fails as a test before anybody watches an out-of-date film.

Install the adapter for your test framework rather than this package alone: `Cueline.Playwright.XUnit`,
`Cueline.Playwright.NUnit` or `Cueline.Playwright.MSTest`. Then the tool:

```
dotnet tool install -g Cueline.Cli
cueline init
```

Everything else — stories, page objects, the look, voices, CI — is in [the README](https://github.com/cueline/cueline).
