# 04 – MCP: writing stories with an AI agent

`cueline mcp` is a [Model Context Protocol](https://modelcontextprotocol.io) server over stdio, for an
agent in your editor (Claude Code, VS Code, any MCP client). It lets the agent read the project's
stories and page objects, render a story, and read what the render produced and why a step failed:
which step, why, on which line and what the page looked like. **Without `--beginner` it edits no source file**: the agent
edits with its own tools, and every change goes to a person for review (a branch, a pull request)
before it makes films. The AI is paid once, while the story is written; the recording has no AI in it.

## Connecting it

Claude Code, in the project's folder (where `cueline.json` is, or below it):

```
claude mcp add cueline -- cueline mcp
```

or committed in `.mcp.json`:

```json
{ "mcpServers": { "cueline": { "command": "cueline", "args": ["mcp"] } } }
```

VS Code, `.vscode/mcp.json`:

```json
{ "servers": { "cueline": { "type": "stdio", "command": "cueline", "args": ["mcp"] } } }
```

Any other client starts the same command. `--project <folder>` names the project when the client
starts the server elsewhere; `--assembly <dll>` pins the built test assembly (otherwise the newest
build of the project's test projects is used).

In a TypeScript project the command is `claude mcp add cueline -- npx --no-install cueline mcp`.

**A TypeScript project** (`"test.command"` in `cueline.json`) has no assembly to name and nothing to
build: `list_stories`, `read_story` and `lexicon_check` ask the tests (a listing run, then a describing
run per story), `read_story` finds a story by the name it gives `story(test, 'Name', ...)` (or its
`slug:`), and the house rules, `write_story` and `cueline://docs/readme` are the TypeScript ones. See
[Cueline for TypeScript](../typescript/README.md#writing-stories-with-an-ai-agent-cueline-mcp).

## Tools

| Tool | What it does |
|---|---|
| `list_stories` | every story: slug, title and chapters per language, steps, the file that declares it |
| `read_story` | a story's source and the page objects it uses |
| `list_page_objects` | the page objects, and how each reaches the camera |
| `render` | builds (.NET) and runs `cueline render`; `framesOnly` is true by default; on failure returns where it stopped |
| `read_guide` | the `guide.md` a render wrote, and the step pictures |
| `read_report` | what the last render run through the server printed — including the `frames`, `smooth` and `WARNING:` lines — and where it stopped |
| `doctor` | `cueline doctor`; also starts the browser once, as a render does, and says which voice could be used here; installs nothing (with Selenium, that start may download its driver) |
| `lexicon_check` | `cueline lexicon check`; with `sentence`, `cueline lexicon show` for one sentence before any story says it (free) |
| `voices` | `cueline voices`; `engine` lists another engine (e.g. azure) before `cueline.json` names one, `voice` + `language` speak one sample sentence (a cloud engine bills it) |

`render` takes `slug`, `language`, `framesOnly`, `silent`, `build`, `assembly` and `timeoutSeconds`
(900 by default, at most 3600); a long render reports its progress line by line. `--strict` is not a
tool option: run `cueline render … --strict` from the shell, or read the smoothness lines with
`read_report`.

### When a step fails

Secrets in error messages and test output are shown as `[hidden]` in `failure.json`, the console and the
tools' answers.

`render` and `read_report` return where it stopped:

```json
"failure": {
  "slug": "publishing-a-note",
  "run": "frames",
  "step": 3,
  "position": 3,
  "kind": "action",
  "cue": { "en": "Click Publish." },
  "exception": "TimeoutException",
  "message": "Timeout 2000ms exceeded.\nCall log:\n  - waiting for GetByRole(AriaRole.Button, new() { Name = \"Publish\" })",
  "locator": "GetByRole(AriaRole.Button, new() { Name = \"Publish\" })",
  "source": ["C:\\src\\notes\\Stories\\PublishingANote.cs:24"],
  "screenshot": "C:\\src\\notes\\.cueline\\cache\\work\\publishing-a-note\\failure.png"
}
```

`step` is the step's number as the guide numbers it, `position` its place in the list `Story()`
returns (work off camera included), `source` the project's own lines the failure came through, ending
with the line the step is written on. Any `cueline render` that fails on a step writes the same to
`.cueline/cache/work/<slug>/failure.json` (and `failure.png`), with or without the server. A Selenium
story's `locator` is the `By` as Selenium writes it (`By.CssSelector: #search`); a desktop story's
picture is the application's recorded rectangle, left out when another program's window is over it.

## Resources

| URI | What it is |
|---|---|
| `cueline://docs/writing-stories` | the house rules of a story (C# or TypeScript, as the project is) |
| `cueline://docs/readme` | the README and every top-level page of `docs/` after it (or the TypeScript page in a TypeScript project) |
| `cueline://schema/cueline.json` | the JSON schema of `cueline.json` |
| `cueline://project/cueline.json` | this project's `cueline.json` |
| `cueline://docs/agent-guide/{part}` | this guide, one part each: `readme`, `01-writing-stories`, `02-scenes-and-animations`, `03-render-and-checks`, `04-mcp`, `05-a-film-from-pictures`, `05-a-film-from-pictures-pl` |

The guide is a resource template, listed under resource templates; read a part by its full URI,
e.g. `cueline://docs/agent-guide/02-scenes-and-animations`.

## Prompts

| Prompt | Argument | What it asks for |
|---|---|---|
| `write_story` | `feature` — what the story should show | a new story by the house rules, with the one-sentence description the person gives, rendered frames-only until it plays, left for review |
| `make_scene` | `scene` — what the scene or board should show | an animated HTML scene or board built by the rules of [02](02-scenes-and-animations.md), with the steps to check it |

A prompt is started by the person, not the agent: in Claude Code it is `/mcp__cueline__write_story`
or `/mcp__cueline__make_scene`, in VS Code the `/` menu of the chat. An agent working on its own reads
the same rules from the resources.

## The agent's loop

1. `doctor` — is the machine ready? If not, tell the person which command fixes what.
2. `list_stories`, `read_story`, `list_page_objects` — learn the project's style.
3. Read `cueline://docs/writing-stories` (and part 02 for a scene); write or fix the story with your
   own editing tools.
4. `render` with `framesOnly` → `read_guide`. On failure, open the screenshot it names, fix the
   line it names, render again.
5. `lexicon_check` → fix words in `"lexicon"` ([Pronunciation](../narration.md#pronunciation)).
6. When it plays and reads well: `render` with `framesOnly: false` (the film; paid for a cloud voice),
   then `read_report` — look for `WARNING:` lines and `smooth …` ([03](03-render-and-checks.md)).
7. Leave the change as a branch or pull request for a person.

What the server will not do: read or run anything outside the project, its cache and its films
folder (a path that leads out, by `..`, an absolute path or a link, is refused); run any project but
this one; install anything; reach the network itself (`voices` asks a cloud engine with the project's
own key, as the command does). Every command runs in a child process with a time limit. The server is
the official C# SDK, `ModelContextProtocol.Core` (Apache-2.0; see
[THIRD-PARTY-NOTICES.md](../../THIRD-PARTY-NOTICES.md)).

## For a person who does not program: `--beginner`

```
claude mcp add cueline -- cueline mcp --beginner
```

Started with `--beginner`, the server also starts in a folder with no `cueline.json` (it finds the
project in a folder directly below it, or else in `Documents\Cueline`), and adds seven tools. Most of them
write files, because the person on the other side has nobody to review a change and no way to make it by
hand. They write nothing but these: the new project with its first story, `cueline.json`, a story and its
boards made from a document, and outside the folder only the key store and a shared lexicon that did not
exist yet.

| Tool | What it does |
|---|---|
| `suggest_voice` | for a `language` (default `en`): the default voice (Piper), whether Cueline Voice can be suggested (installed, or this machine can run it), every other option with why, and what to check before publishing. Changes nothing |
| `create_project` | makes a project: `folder` (left out, the `Cueline` folder in the person's Documents; otherwise a full path or a folder below where the server started; not a network path), `address` (where the film starts; left out, `"url"` in `cueline.json` is written commented out, to be set later), `languages` (default `en`), `engine` (default the free `piper`), `markAiNarration` (the person's answer to whether the film says its narration is AI-generated; left out, it is marked). Refused when there already is one |
| `setup_film` | writes the person's choices into `cueline.json` and keeps its comments: `name`, `logo`, `accent`, `background`, `text` (colours as `#rrggbb`), `highlight` (`dim`, `outline`, `none`), `music`, `languages`, `engine`. A logo or music file has to be inside the project |
| `connect_voice` | `engine`: `azure`, `elevenlabs`, `google` or `openai`. Opens a page on `localhost` (a one-time address) where the person pastes the key — and, for Azure, the region; it is saved in the `cueline` user-secrets store and checked by listing the engine's voices (free). The answer names the settings saved, never their values |
| `film_from_document` | `document` (a `.md` inside the folder), `slug`, `description` (what the film is about, one sentence the person gives, in the document's language; written into the story): `#` is the title, each `##` a board whose list items appear one by one, the paragraphs are the narration; `<name>.<lang>.md` adds a language; `<!-- scene: file.html -->` in a section shows that page instead of the board. Writes the boards to `{assets}/<slug>/` and the story to `Stories/`; returns the plan to show the person before rendering |
| `shared_lexicon` | `file` (default `~/.cueline/lexicon.json`): makes the person's shared lexicon when there is none (an empty list of words for each language of the project) and adds it to `"lexiconFiles"` in `cueline.json`; a file that is already there is only linked, and one already listed is left alone. Refused for a file that is not `.json` or not a lexicon, with `cueline.json` left as it was |
| `open_film` | the newest finished film (of `slug` and `language` when given), opened in the video player |

Without `--beginner`, `cueline doctor` says whether Cueline Voice can be used.

The server's instructions add: talk in plain words, one question at a time with a default, show no
code; start with the free voice; never ask for a key in the chat — `connect_voice` is the only way a
key comes in; finish with `open_film`.

**The shared lexicon.** Right after `create_project` the agent offers it, once, in a sentence or two
with an example from the person's trade, and calls `shared_lexicon` only after a yes. It is one file in
the person's profile with the words of their trade — company and product names, abbreviations, words
borrowed from another language — that every project lists in `"lexiconFiles"`, so the narrator says
them the same way in every film and every app; a project's own `"lexicon"` still wins over it. How to
write a word, with phonemes (IPA) when a respelling is not enough: [Pronunciation](../pronunciation.md).
