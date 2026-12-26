# @cueline/cli

The `cueline` command line for a TypeScript project — `init`, `doctor`, `render` and the rest — with no
.NET installed.

```
npm install --save-dev @cueline/cli @cueline/e2e
npx --no-install cueline init
npx --no-install cueline doctor
npx --no-install cueline render how-to-get-started
```

`@cueline/cli` is a small launcher. The program itself — the same standalone `cueline` attached to each
GitHub Release, with the Playwright driver beside it — is in one package per platform, which npm installs
as an optional dependency for the machine it runs on:

| Package | Platform |
|---|---|
| `@cueline/cli-win32-x64` | Windows x64 |
| `@cueline/cli-linux-x64` | Linux x64 |
| `@cueline/cli-darwin-arm64` | macOS on Apple silicon |
| `@cueline/cli-darwin-x64` | macOS on Intel |

There is no npm package for Linux or Windows on Arm (`linux-arm64`, `win32-arm64`) yet: the release builds
the standalone program, and so the npm packages, for the four platforms above only. On those machines
`cueline` says so; use the .NET tool there (`dotnet tool install --global Cueline.Cli`, which is built for
`linux-arm64` and `win-arm64` too).

On Windows: Cueline's own code is MIT; the Microsoft components in it stay under Microsoft's terms, which
apply to whoever uses the program. The details are in the
platform package's `THIRD-PARTY-NOTICES.md`.

Nothing is downloaded at install or at run time. Arguments, stdin, stdout and the exit code pass through
unchanged. When npm left the platform package out (`--omit=optional`, or a `package-lock.json` made on
another platform), `cueline` says which package to install.

All packages carry Cueline's own version: `@cueline/cli`, every platform package and `@cueline/e2e` of
one release have the same number.
