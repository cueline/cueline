# Set up Cueline with your coding agent

A fresh computer, a coding agent in a terminal — Claude Code, Codex, GitHub Copilot, Cursor,
any agent that can run commands — and one prompt. Paste it, change its first line to the
technology you film with, and the agent installs what that technology needs, makes a first project
and renders its first film.

This is the way in **before** Cueline is on the machine. Once it is, `cueline mcp` gives the agent
the stories, page objects and films themselves (see [MCP](../agent-guide/04-mcp.md)).

## What the agent will do

- **Look before it installs.** Every tool is checked first (`dotnet --list-sdks`, `node --version`,
  `ffmpeg -version`, …); what is already there is left alone.
- **Ask before each system-wide install** — an SDK, Node.js, Chrome — and say the command first.
  Cueline's own installers (`cueline install ffmpeg`, `browsers`, `piper`) are run by Cueline, which
  says what it runs.
- **Install Cueline Voice only when you ask.** It is an optional voice for Windows with an NVIDIA graphics
  card: `cueline install cueline-voice` names both downloads (about 13 MB and about 7 GB), their sites and
  licences, and asks before each ([Narration](../narration.md#cueline-voice)). `--yes` agrees to both: the
  agent runs `--dry-run` first, shows you that text and does not add `--yes` without your consent.
- **Never touch secrets.** The free voice, Piper, needs no key. A cloud voice (Azure, ElevenLabs,
  Google, OpenAI) needs one: the agent tells you which variable to set and you set it yourself — it never
  asks you to paste a key into the chat.
- **Finish on proof:** `cueline doctor` with nothing missing, and the path of the first `.mp4`.

## The prompt

Change `TECHNOLOGY:` to one of `dotnet-playwright`, `dotnet-selenium`, `typescript-playwright`,
`windows-desktop`, and `FOLDER:` to where the project should go. Then paste the whole block.

```text
TECHNOLOGY: dotnet-playwright
FOLDER: ~/cueline-first-film

You are setting up Cueline (https://cueline.maybesolutions.com) on this computer: a tool that turns
UI tests into narrated tutorial videos. Install what the TECHNOLOGY above needs, make a first project
in FOLDER and render its first film. Work step by step and report each result in one line.

Rules:
1. Detect the operating system first (Windows, macOS, Linux). "windows-desktop" works on Windows
   only: on another system stop and say so.
2. Before installing anything, check whether it is already there. Keep what is installed if its
   version is enough.
3. Before each system-wide install (an SDK, Node.js, a browser, a package manager) show the exact
   command and wait for my yes. Prefer the system's package manager: winget on Windows, Homebrew on
   macOS, the distribution's own on Linux. If a command fails, read its message, check the vendor's
   official install page, and try once more; then stop and tell me what failed.
4. Never ask me for a password, API key or token, and never write one to a file or a command line.
   If something needs a key, tell me the variable name and let me set it myself.
5. After installing a tool that changes PATH, open a new shell (or reload PATH) before using it.
6. Do not edit system settings. If `cueline doctor` asks for one (for example the display scale for
   desktop films), tell me what to change and where.

Steps:
A. Prerequisites for the TECHNOLOGY:
   - dotnet-playwright, dotnet-selenium, windows-desktop: the .NET 10 SDK (`dotnet --list-sdks`
     shows a 10.x line). Windows: `winget install Microsoft.DotNet.SDK.10`; macOS:
     `brew install --cask dotnet-sdk`; Linux: Microsoft's packages for the distribution or
     `dotnet-install.sh --channel 10.0`.
   - dotnet-selenium also: Google Chrome (`winget install Google.Chrome`, `brew install --cask
     google-chrome`, or the distribution's package). Selenium Manager fetches the driver by itself.
   - typescript-playwright: Node.js 20 or later (`node --version`). Windows:
     `winget install OpenJS.NodeJS.LTS`; macOS: `brew install node`; Linux: the distribution's
     package or nvm. No .NET SDK is needed.
B. Cueline itself:
   - .NET technologies: `dotnet tool install -g Cueline.Cli` (or `dotnet tool update -g Cueline.Cli`
     when it is there), then `cueline --version`.
   - typescript-playwright: in FOLDER, `npm init -y`, then
     `npm install --save-dev @playwright/test @cueline/cli @cueline/e2e`, then `npx --no-install cueline --version`.
C. The project, with no questions asked (`--yes`):
   - dotnet-playwright: `cueline init FOLDER --yes`
   - dotnet-selenium: `cueline init FOLDER --driver selenium --yes`
   - windows-desktop: `cueline init FOLDER --target desktop --yes`
   - typescript-playwright: in FOLDER, `npx --no-install cueline init --yes`
   Read what init prints under "Next" and follow it; it names the build and render commands for
   this project.
D. What films need, in the project folder (prefix every `cueline` with `npx --no-install` for typescript-playwright):
   - .NET technologies: `dotnet build`
   - `cueline install ffmpeg`
   - dotnet-playwright: `cueline install browsers`; typescript-playwright:
     `npx playwright install chromium`. Selenium and desktop need no browser install.
   - `cueline install piper` (the free, offline voice; on macOS first `brew install pipx`, `pipx ensurepath`,
     a new terminal, `pipx install piper-tts`). Run it without `--yes` first: it downloads nothing and names
     the publisher, licence, size and restrictions. Show me that text, wait for my yes, and only then run
     `cueline install piper --yes`.
E. `cueline doctor`. For every line marked MISSING run the fix it names under "run:", then run
   doctor again, until nothing is missing. Warnings may stay; list them for me.
F. The first film: run the `cueline render … how-to-get-started` command init printed. Report the
   path of the .mp4 it wrote and its length.

At the end give me a short summary: what was installed (with versions), what was already there,
any warning doctor left, and the path of the film.
```

## After the first film

- **Your own application.** Point the story at it: `"url"` in `cueline.json` for a web application, or
  `Launch` in the story's options for a desktop program, then write the steps — [Getting started](../getting-started.md) walks through them.
- **Tests you already have.** Run `cueline init` in the folder of the existing test project instead
  of making a new one; it adds Cueline to it and shows every change first.
- **A cloud voice.** Set `"engine"` of a language in `"voices"` of `cueline.json` to `azure` (or
  `elevenlabs`, `google`, `openai`); `cueline doctor` then names the key it reads and where to put it. Set it
  yourself.
