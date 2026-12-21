## What and why

<!-- One or two sentences. Link the issue: Closes #… -->

## Checked

- [ ] What `docs/CONTRIBUTING.md` ("Building and testing") runs: `dotnet build Cueline.slnx -c Release -warnaserror`, `dotnet test Cueline.Ci.slnf -c Release --filter "Category!=Ui"`, `npm test` in `packages/e2e` and `packages/cli`: paste the last lines
- [ ] README and `docs/`, `CHANGELOG.md` (`## Unreleased`) and `docs/schema/cueline.schema.json` follow the change, if users see it
- [ ] Heavy checks the change touches (browser, desktop, render, narrator), see `docs/CONTRIBUTING.md`
