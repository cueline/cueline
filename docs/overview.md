# Cueline: narrated films from your end-to-end tests

Cueline turns an end-to-end test into a narrated tutorial film, in every language you ship, without
recording anything by hand. With the film come subtitles, a written step-by-step guide and a picture
of every step. This is the technical documentation; the product itself is presented at
[cueline.maybesolutions.com](https://cueline.maybesolutions.com).

## What it is

You write a **story**: ordinary test code, with a step for each action and the sentence said over it,
in each language. The story stays a test: `dotnet test`, `npx playwright test` or `cypress run` play it
at test speed and draw nothing. `cueline render` plays the same test to film it. The recording has no
AI in it: a story is code, played the same way every time, so the next release makes the same films
again, and narration already said costs nothing the second time.

## How it works

![One cueline render: describe, speak, measure, record, cut](diagrams/flow.svg)

Cueline is two programs that share nothing but files:

1. **Record.** Your tests, in whichever thread you use, play the story in a real browser or on the
   Windows desktop. Each run writes down what it did and when: the steps, how long each action takes,
   the timeline of the take and its video.
2. **Contract.** What they write is a handful of plain files in folders, the same from every thread:
   [the recording contract](contract/README.md).
3. **Render.** `cueline` says the cues, fits the recording to the speech and cuts a film per language,
   with its subtitles, chapters, description and guide.

That split is why one `cueline` serves C# on Playwright, Selenium and the Windows desktop, and
TypeScript on Playwright Test and Cypress: [Architecture](architecture.md) shows the packages.

## Where to go next

| You want to | Read |
|---|---|
| pick the packages for your tests | [Which thread to use](choose-a-thread.md) |
| make a first film in five minutes | [Quick starts](quick-start/README.md), one per thread and test framework |
| learn the story, the project and the first render properly | [Getting started](getting-started.md) |
| look up a command or a setting | `cueline --help`, [`cueline.json` key by key](https://cueline.maybesolutions.com/docs/cueline-json/) |
| know which version of what is in a release | [Packages and versions](https://cueline.maybesolutions.com/docs/architecture/) |
| write a test runner for another language | [The recording contract](contract/README.md) |
| let an AI agent write stories | [Cueline for AI agents](agent-guide/README.md) |

Every page of the documentation is listed in [All documentation](README.md). The source, the issues and
the releases are on [GitHub](https://github.com/cueline/cueline).
