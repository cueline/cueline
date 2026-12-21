# Recording in Windows Sandbox: `--isolated`

The frame guard stops a take when something of yours comes over it; isolation makes sure nothing of
yours is there at all. `cueline render <assembly> <slug> --isolated` — or `"isolation": "sandbox"` in
`cueline.json` — measures and records the story inside
[Windows Sandbox](https://learn.microsoft.com/windows/security/application-security/application-isolation/windows-sandbox/),
a clean, disposable Windows that runs in a window of its own. Mail, Teams and notifications live on
your desktop, not in the Sandbox, and the mouse the story moves is the Sandbox's: yours stays free.
The narration before and the cut after stay on your machine, exactly as without isolation.

```
checkout  in  C:\src\shop\tests\Shop.Stories  (recorded in Windows Sandbox)
recording  Checkout  in Windows Sandbox
sandbox    starting Windows Sandbox (wsb) — C:\src\shop\tests\Shop.Stories\.cueline\cache\sandbox\cueline.wsb
sandbox    started
sandbox    installing 01-Shop.msi
sandbox    copying the tests in
sandbox    measuring
sandbox    recording
```

**What the Sandbox gets**, and how:

| From this machine | Inside the Sandbox | Access |
|---|---|---|
| the test project's build output | `C:\Cueline\in\tests`, copied to `C:\Cueline\project\tests` | read-only |
| the story's working folder (`.cueline/cache/work/<slug>`) | `C:\Cueline\cache\work\<slug>` — the recording lands there as always | **read and write** |
| the staging folder (`.cueline/cache/sandbox`) | `C:\Cueline\cache\sandbox` — the script, and the Sandbox's answers | **read and write** |
| assets and scripts, when the project has them | `C:\Cueline\in\assets`, `C:\Cueline\in\scripts` | read-only |
| .NET: the whole installation folder `dotnet` is in (or `DOTNET_ROOT`) | `C:\Cueline\tools\dotnet` — `DOTNET_ROOT` and the machine's `PATH` point at it | read-only |
| ffmpeg, for a desktop story | `C:\Cueline\tools\ffmpeg` — on the machine's `PATH` | read-only |
| Playwright's browser, for a web story | `C:\Cueline\tools\ms-playwright` | read-only |
| your own folders, `"sandbox.folders"` | the same path as here, or the one you name — mapped, never copied | read-only, unless `"write": true` |
| the fonts of `"requires.fonts"` | copied into the staging folder, installed for every user before anything runs | — |

The rest of the cache — other stories, every spoken clip — and the films folder are not shared: the
recording writes no film, the films are cut here. The clipboard,
microphone, camera and printers are switched off in the generated configuration — the clipboard and
the microphone are on by default in Windows Sandbox. Nothing is downloaded: the Sandbox is a clean
Windows with no .NET, so the tools the story already runs with are lent read-only. Inside, the story
reads a copy of your `cueline.json` with only the folders changed.

**The application under test.** A desktop application, or anything else the story needs, is
installed first, in order, from installers you name:

```json
"sandbox": {
  "installers": [ { "path": "setup/Shop.msi", "args": "/quiet" } ],
  "memoryInMB": 4096,
  "networking": true,
  "vGpu": true,
  "timeoutMinutes": 30
}
```

`.msi`, `.exe`, `.ps1` and `.reg` are understood; each is copied into `.cueline/cache/sandbox/installers/`.
A `.reg` file is imported with `reg import` and takes no `args`.

**Who installs.** The bootstrap — and so every installer, `.reg` import, font and variable — runs
as the Sandbox's own user, `WDAGUtilityAccount`, a member of Administrators. With `wsb` it is started
by `wsb exec … -r ExistingLogin` (the signed-in user); without `wsb`, by the `.wsb` file's logon
command, which runs as the same user. Neither asks for elevation, so the first lines of
`sandbox.log` say which account it is and whether it holds administrator rights (`running as …, as
administrator`). Writing `"sandbox.env"` for the whole machine needs them: a run without them stops
there and says so. Fonts do not: without them they are installed for the Sandbox's user only, with a
warning in the log. An installer that asks
for elevation itself would wait for a prompt nobody answers — give it its silent switches.

**Your own folders: `"sandbox.folders"`.** Test data and an application's build used without an
installer stay where they are; the Sandbox sees them through Windows Sandbox's mapped folders — never
copied, so a 20 GB folder costs nothing and adds no time:

```json
"sandbox": {
  "folders": [
    { "host": "C:\\MyStudio\\_Tests\\Source" },
    { "host": "../App/bin/Release", "sandbox": "C:\\App" },
    { "host": "C:\\MyStudio\\_Tests\\Output", "write": true }
  ]
}
```

`host` is on this machine, relative to the project or absolute, and has to exist. `sandbox` is where
it appears inside: left out or `null`, the **same path** as here, so absolute paths in your tests keep
working. It has to be an absolute path on `C:` — the Sandbox has no other drive, so a folder on `D:`
needs a `sandbox` of its own — and may not be `C:\Cueline` (Cueline's), below `C:\Windows` or
`C:\Users` itself or the Sandbox's own profiles below it (`WDAGUtilityAccount`, `Public`, `Default`), or `C:\Program Files`, `C:\Program Files (x86)` or
`C:\ProgramData` itself (a folder below them is fine: `C:\Program Files\Vendor\Filters`). Two entries
cannot share one place or sit one inside the other. A folder of yours below `C:\Users\<you>` (a
repository in your profile, say) keeps its path inside, as any other. Every folder is read-only unless `"write": true`; what the Sandbox
writes there lands in the folder on this machine. Each rule is checked before the narration is made.

**Fonts.** Every family of `"requires.fonts"` is installed inside before anything else runs. Cueline
finds its files on this machine — the font registry for every user (`HKLM`) and for you (`HKCU`), and
your own font folder — copies the `.ttf`, `.otf`, `.ttc` and `.otc` files into
`.cueline/cache/sandbox/fonts/`, and the bootstrap copies them into `C:\Windows\Fonts` and registers
them under `HKLM` (as an administrator; otherwise into the Sandbox user's own font folder and `HKCU`),
loads them into the session and tells running programs. Files in your own Windows font folder are
never copied: the Sandbox runs this machine's Windows build, so Windows' own fonts (Segoe UI, say)
are there already. A font already there is left alone, and one that cannot be installed is a warning
in `sandbox.log`, never the end of the run. A family this machine does not have is the usual check
before the render; one it has without a file Windows can install (a `.woff` only) is a warning.

**The environment: `"sandbox.env"`.** Your own environment variables stay on your machine. What the
application needs is named here and set for the whole machine inside the Sandbox, before the fonts
and the installers, so they, the story and the application all see it:

```json
"sandbox": { "env": { "MYSTUDIO_DATA": "C:\\MyStudio\\_Tests\\Source" } }
```

What Cueline or Windows sets cannot be set this way — `PATH`, `DOTNET_ROOT`, `PLAYWRIGHT_BROWSERS_PATH`,
any `CUELINE_` variable, `ComSpec`, `SystemRoot`, `windir`, `PSModulePath` — because for the whole
machine it would replace theirs. Inside the Sandbox
`CUELINE_SANDBOX` is `1` for the whole machine, so a story — and the application it drives — can
tell it runs there. `"sandbox.folders"` and `"sandbox.env"` are one setting for the whole project: a
line or a story's `[CuelineSetting]` cannot change them.

**.NET inside.** The folder lent is the whole .NET installation `dotnet` runs from (`DOTNET_ROOT` when
it is set) — `sdk\`, `host\` and `shared\` with **every runtime installed here**:
`Microsoft.NETCore.App`, `Microsoft.WindowsDesktop.App` and `Microsoft.AspNetCore.App`, each in every
version you have. The bootstrap sets `DOTNET_ROOT` and puts the folder on `PATH` for the whole
machine, so an application the story starts by its own `.exe` (say, a WPF app on the .NET 8 Desktop
Runtime) finds its runtime too. Only what this machine has is lent: a runtime missing here, or one
for another processor (x86), is missing inside as well — install it here, or with an installer.
Inside the Sandbox, `localhost` is the Sandbox itself — a story pointed at `http://localhost:5000`
on your machine gets a warning; install the application inside, or use an address the Sandbox can reach.
Only the build output reaches the Sandbox unless you share more: a desktop story that starts its
application from a path on your machine (`..\..\App\bin\...`, `C:\Program Files\...`) needs that
folder in `"sandbox.folders"` or the application installed by an installer, and your environment
variables and `dotnet user-secrets` stay on your machine (name what is needed in `"sandbox.env"`).

**How it runs.** Everything is written to `.cueline/cache/sandbox/`: `cueline.wsb` (open it to start
the same Sandbox by hand), `bootstrap.ps1`, the Sandbox's `cueline.json`, and the files the Sandbox
answers with — `started`, `sandbox.log` (streamed into the render's output) and `result.json`
(written last, by renaming a finished file). With the `wsb` command line (Windows 11 24H2 and later)
Cueline runs `wsb start --config`, opens the Sandbox's desktop with `wsb connect`, runs the script
with `wsb exec` and closes it with `wsb stop`. Without it, `WindowsSandbox.exe` opens `cueline.wsb`,
whose logon command runs the script and shuts the Sandbox down when it is done. Windows runs one
Sandbox at a time, so a run with one open already is refused.

## A queue in one Sandbox

A [queue](render.md#many-films-one-after-another-a-queue) with `--isolated` —
`cueline render <assembly> --all --isolated` — does not start a Sandbox per film. It goes in three
steps:

1. **The narration of every film**, here, as a single render says it first. A film whose narration
   fails is not recorded.
2. **One Sandbox records them all.** It is started and set up **once** — the tools lent, the fonts,
   `"sandbox.env"`, the installers, the tests copied in — and then plays every film in turn: its
   measuring run when one is due, then its recordings. Every queued story's working folder is shared
   with write access, each on its own; the work folder as a whole is not. Each story answers on its
   own in `.cueline/cache/sandbox/stories/`: `<slug>.started`, then `<slug>.json` (written whole),
   which this machine reads as it comes. A story that fails is that story's result and the next one
   plays (unless `--stop-on-error`).
3. **Each recorded film is cut here**, once the Sandbox is done. Not while the next one records:
   ffmpeg would take the processor from the recording running beside it, and a recording short of
   processor drops frames.

The application under test has to be closed between films; a story's own teardown does that. For
what a teardown leaves open, name a script in **`"sandbox.betweenStories"`**:

```jsonc
"sandbox": { "betweenStories": "{scripts}/close-app.ps1" }
```

It is copied into the staging folder and run inside, with Windows PowerShell, between two films —
never before the first or after the last. A script that fails is a warning in the log; the next film
plays. One for the whole project.

**Time.** Setting up has `"sandbox.timeoutMinutes"`. Each film then has `--timeout` — or, without it,
`"sandbox.timeoutMinutes"` again — from when the Sandbox starts it (the time between two films counts
towards the next). Nothing on this machine can end one play inside the Sandbox, so a film over its
time **closes the Sandbox** and is failed, and the films it did not reach get a new Sandbox. That
needs `wsb`: without it the Sandbox cannot be closed from here, and the films left are failed with why.

**STOP.** The cache's `STOP` file is not shared with the Sandbox; this machine looks for it and passes
it on (`.cueline/cache/sandbox/stop`). The film being recorded finishes, and the rest are skipped.
A `STOP` during step 1 stops before the Sandbox starts: nothing is recorded, and the narration said
so far is kept for the next run.

The Sandbox of a queue is set up from the project's own `"sandbox"` settings; a story whose line or
`[CuelineSetting]` changes them gets a warning, since one Sandbox has one set of them. Its desktop
has to hold the largest picture among the films.

**Limits.** The Sandbox's window size sets its desktop size, and Microsoft documents that it cannot
be configured. A desktop story waits up to two minutes for a desktop big enough for the picture and
says so in the output: maximise the Sandbox window on a display big enough. Do not minimise the
window while it records. The Sandbox has the same Windows build as your machine. `--isolated`
cannot be combined with `--frames-only`, which films nothing a Sandbox would keep out of the frame.

**Before the first run**, `cueline doctor` says what isolation needs:

```
isolated         recording in Windows Sandbox, for cueline render --isolated:
edition          Professional — has Windows Sandbox
sandbox feature  off — to switch it on, run in PowerShell as administrator, then restart: Enable-WindowsOptionalFeature -Online -FeatureName Containers-DisposableClientVM -All
virtualization   on
wsb              not found (Windows 11 24H2 brings it) — ...
```

Windows Sandbox needs Windows Pro, Enterprise or Education (not Home), virtualization in the
firmware, and the Windows Sandbox feature. Cueline never switches the feature on itself: that needs
an administrator and a restart, so doctor prints the command and leaves it to you.
