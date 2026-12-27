# Contributing

## The licence of what you send

Cueline is under the [MIT licence](../LICENSE). By opening a pull request you agree that your contribution
is under the same licence, and that you have the right to give it. There is no contributor licence
agreement to sign, and you keep the copyright to your work.

Everyone taking part follows the [code of conduct](../.github/CODE_OF_CONDUCT.md). A vulnerability is
reported privately: [security policy](../.github/SECURITY.md).

## Building and testing

CI (`.github/workflows/ci.yml`, on every pull request and push to `main`) runs the fast suite on Linux,
the unit tests on Windows (where the 18 Windows-only ones run instead of skipping), and the browser tests
with the Playwright and Selenium adapters on Windows. Run the fast suite in the repository root before a
pull request, and put the result in it:

```
dotnet build Cueline.slnx -c Release -warnaserror
dotnet test Cueline.Ci.slnf -c Release --filter "Category!=Ui"
```

and `npm ci && npm run build && npm test` in `packages/e2e` and `npm test` in `packages/cli`.
`Cueline.Ci.slnf` holds every library under `src/`, the unit tests and the conformance cases — no
browser, network, desktop or speech. CI installs ffmpeg and Playwright's Chromium, so the tests on real
encoded video and on photographed pages run there; without them on your machine they are skipped, not
failed. The build must have zero warnings; the
Windows-only projects (`Cueline.Desktop`, the Windows OCR of `cueline scan`) build on Linux through `EnableWindowsTargeting`.

`test/integration/browser` and the six Playwright and Selenium projects in `test/adapters` run in CI with
a skip, or a project with no test run, counted as a failure. A test marked `[Trait("Category", "LocalOnly")]`
passes on a developer's machine but not on GitHub's runners: CI leaves it out, your local run and the
command above still run it. Mark a test so only when it cannot be made to fail on your machine, and keep it
running there. A release (`.github/workflows/release.yml`)
runs all of `ci.yml` on the tagged commit, plus the real Piper download (`CUELINE_NETWORK_TESTS=1`) and the
xUnit template test against the packages of that run (`PACKED_CUELINE_FEED`), and publishes nothing if
one fails. `.github/workflows/key-window-stress.yml` runs the key window test 200 times on Linux when a
pull request touches the window or its test.

The other heavy checks are not in CI: desktop tests (`test/integration/desktop` and the desktop adapters),
the Atlas stories the conformance cases come from (`test/fixtures/atlas`,
`test/fixtures/atlas-selenium`, headless on the local reference site in `test/site`, no network), render,
speech and scaffolds. Run the
one your change touches by hand, with `dotnet test <project> -c Release`. Desktop tests move the real
mouse: run them only on a machine nobody else is using.

### The npm packages

`packages/e2e` (`@cueline/e2e`) and `packages/cli` (`@cueline/cli`) say `0.0.0` in their `package.json`:
`tools/release/pack-npm.ps1` stamps the release's version on a copy and packs it, with the platform
packages, into `artifacts/npm/`; `.github/workflows/release.yml` runs it and publishes them with every
release. In `packages/e2e`:

```
npm ci            # CYPRESS_INSTALL_BINARY=0 skips Cypress's own download; only its types are needed here
npm run build     # dist/, with the .NET package's browser scripts copied in from src/core/Cueline/Browser
npm test          # unit tests, against dist/
```

`npm test` in `packages/cli` checks the launcher against a stand-in program.

### Package versions

Every version is in `Directory.Packages.props` (central package management): a project says
`<PackageReference Include="..." />` with no `Version`, and a new package gets a `<PackageVersion>` line
there. Packages come from nuget.org only (`nuget.config`).

## The documentation online

The pages of `docs/` are published in the knowledge base, <https://cueline.maybesolutions.com/docs/>,
which is built outside this repository: nothing here publishes a site.

## Releasing

A tag `v<version>` on `main` releases that version through `.github/workflows/release.yml`:

1. Write the section `## <version>` of `CHANGELOG.md`: it becomes the notes of the GitHub Release
   (`tools/release/notes.sh`).
2. Run every test on your machine, `LocalOnly` included, since CI leaves those out:

   ```
   dotnet test Cueline.Ci.slnf -c Release --filter "Category!=Ui"
   dotnet test test/integration/browser -c Release
   ```

   and each of the six browser adapters in `test/adapters` (`playwright-*` and `selenium-*`) with
   `dotnet test <project> -c Release`.
3. Tag and push: `git tag v2.1.0 && git push origin v2.1.0`. A version with `-` (`2.1.0-preview.1`) is
   a pre-release.

The workflow then:

- packs every NuGet package with the tag's version. The `cueline` .NET tool (`Cueline.Cli`) is a small
  pointer package plus one `Cueline.Cli.<rid>` package per platform (win-x64, win-arm64, linux-x64,
  linux-arm64, osx-x64, osx-arm64), each carrying only its own platform's Playwright driver;
  `dotnet tool install -g Cueline.Cli` picks the right one;
- builds the standalone `cueline` program (self-contained, no .NET needed) for win-x64, linux-x64,
  osx-arm64 and osx-x64 (macOS on a macOS runner) with `tools/standalone/publish.sh`, and packs the npm
  packages with `tools/release/pack-npm.ps1`: `@cueline/cli-<platform>` carrying that program,
  `@cueline/cli` and `@cueline/e2e`;
- checks that every package carries the licence files it needs (`tools/release/check-licences.ps1`), and
  publishes nothing if one is missing;
- installs this run's `@cueline/cli` and its linux-x64 package in an empty folder on a fresh Linux
  runner, gets the browser with `cueline install browsers` and takes a picture of a page with
  `cueline shoot`, and publishes nothing if that fails (in a dry run too);
- publishes, in this order, each step a job of its own that waits for the one before it:
  1. the npm packages to npmjs.com, platform packages first (a pre-release under the `next` tag);
  2. the NuGet packages to nuget.org, the tool's platform packages first;
  3. the GitHub Release of the tag with its notes and the standalone archives (and `SHA256SUMS`),
     which `.github/actions/cueline` downloads.

  The three jobs run in the GitHub environment `release`, so a release asks for its approval three
  times, once before each job.

A rerun of the same tag skips what is already published. To try a release without publishing anything,
start it by hand: Actions › release › Run workflow with `dry-run` on (or
`gh workflow run release.yml -f dry-run=true`); the packages are kept as artifacts of the run.

### Trusted publishing (no API keys)

Both registries trust the workflow itself (OIDC), so the repository keeps no API key and no token. The
publishing jobs run in the GitHub environment `release`, and the trusted publisher on nuget.org and on
npmjs.com (for each `@cueline/*` package) is owner `cueline`, repository `cueline`, workflow
`release.yml`, environment `release`. For nuget.org the workflow uses `NuGet/login`, which exchanges the
run's OIDC token for a temporary API key; the variable `NUGET_USER` names the nuget.org account that
owns the policy. `npm publish` uses the OIDC token itself. npm sets a trusted publisher up only on a
package that exists, so the first version of a new npm package has to be published by hand. npm 11.5.1
or later is required; the workflow checks it.

The npm packages carry provenance; the NuGet packages point at their commit through Source Link.
