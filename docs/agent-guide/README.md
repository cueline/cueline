# Cueline for AI coding agents

A guide in parts for an AI coding agent (Claude Code, Copilot in VS Code, any agent with a shell
and an editor) that has to make films with Cueline: write stories, build animated scenes that record smoothly,
render, check, and work through `cueline mcp`. Each part stands alone; read the one the task needs.

Where a part is short, the [documentation](../README.md) has the whole of it, and `cueline.json` is described key by key in
[docs/schema/cueline.schema.json](../schema/cueline.schema.json).

| Part | What it covers |
|---|---|
| [01 – Writing stories](01-writing-stories.md) | steps, a cue per language, page objects and the camera, redaction, frames-only first |
| [02 – Scenes and animations](02-scenes-and-animations.md) | HTML scenes and boards that record smoothly, and how to check them |
| [03 – Render and checks](03-render-and-checks.md) | render, cut, the queue, languages, formats, the checks after a render, where files go |
| [04 – MCP](04-mcp.md) | `cueline mcp`: connecting it, its tools, resources and prompts, the agent's loop |

Setting a machine and a project up is in [Getting started](../getting-started.md) (and, from nothing,
the prompt in [docs/install](../install/README.md)); pronunciation is in
[Narration](../narration.md#pronunciation). Over MCP both are in `cueline://docs/readme`. Three rules
for an agent there:

- **Never wait for input.** Pass `--yes` (or the flags you need) to `cueline init`, so nothing asks.
- **`cueline doctor` until nothing is missing.** It names the fix for each thing under `run:`.
- **Keys are the person's.** A cloud voice reads its key from the user's profile or an environment
  variable; name the variable (`init --engine …` and `doctor` say which) and let the person set it.
  Never write a key into `cueline.json`, a command line or a file in the repository, and never ask for
  one in the chat.

## The same parts over MCP

`cueline mcp` serves every part as a resource, so an agent connected to it reads them without the
repository:

```
cueline://docs/agent-guide/readme
cueline://docs/agent-guide/01-writing-stories
cueline://docs/agent-guide/02-scenes-and-animations
cueline://docs/agent-guide/03-render-and-checks
cueline://docs/agent-guide/04-mcp
```

They are one resource template, `cueline://docs/agent-guide/{part}`, so a client lists them under
resource templates rather than resources. The prompt `make_scene` hands over the rules of part 02
with the scene to make; `write_story` hands over the house rules of a story. See [04 – MCP](04-mcp.md).

## Two rules that hold everywhere

- **Recording has no AI in it.** A story is ordinary test code, played the same way every time. You
  pay for the model once, while the story is written; never call a model or look for a selector
  while it plays.
- **Every change goes to a person.** Leave stories, scenes and settings as a diff (a branch, a pull
  request) for review before they make published films.
