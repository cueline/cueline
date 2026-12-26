# Cueline documentation

The [README](../README.md) is the front page: what Cueline is, the threads, and a five-minute start.
Everything else is here, one topic a page. The same pages are in the knowledge base:
<https://cueline.maybesolutions.com/docs/>.

## Start

- [Getting started](getting-started.md): a first story, `cueline init` (new or existing test project),
  what the installers do, the first render, the packages and the supported API.
- [Set up Cueline with your coding agent](install/README.md): one prompt that sets up a fresh machine.
- [Overview](overview.md): what Cueline is and how a render works.
- [Which thread to use](choose-a-thread.md): Playwright, Selenium or the Windows desktop in C#, or
  TypeScript on Playwright Test or Cypress.
- [Quick starts](quick-start/README.md): a first film for every thread and test framework.

## Writing stories

- [The camera: page objects](camera.md): inheritance, composition or `OnCamera`.
- [Selenium WebDriver](selenium.md): the same stories on Selenium.
- [Cueline for TypeScript](typescript/README.md): Playwright Test and Cypress, with no .NET.
- [Recording a Windows desktop](desktop.md): the light, the frame guard, the display's scale.
- [Meta declarations and the build-time checks](meta/README.md).

## Settings

- [Configuration](configuration.md): where things live, `cueline describe`, `cueline index`, naming
  films, `"requires"`, lines and a story's own settings.
- [The `cueline.json` schema](schema/cueline.schema.json): every key, its type and default.

## Making the film

- [Rendering](render.md): a queue of films, smooth motion, the secrets scan before publishing.
- [Insets, clips and the written guide](insets-clips-guide.md): agendas, end slates, the brand,
  encoding, variants, music, "What's new" films, the guide and its exports.
- [Covering data in the frame](redaction.md).
- [Vertical and square versions for social media](social-formats.md).
- [Recording in Windows Sandbox](sandbox.md): `--isolated`.

## Narration

- [Narration: voices and pronunciation](narration.md): voices (Piper, Cueline Voice, Windows and cloud voices), keys, costs, what to check before publishing,
  the lexicon, cue markup and timing.
- [Pronunciation: `say`, `ipa` and `spell`](pronunciation.md): which field to use, Polish sounds in IPA,
  which engines read phonemes, and how to hear a word before a film.

## AI agents

- [Cueline for AI coding agents](agent-guide/README.md): writing stories, scenes that record smoothly,
  render and its checks.
- [A film from pictures](agent-guide/05-a-film-from-pictures.md)
  ([po polsku](agent-guide/05-a-film-from-pictures-pl.md)): a vertical promo from photos.
- [Writing stories with an AI agent](agent-guide/04-mcp.md): `cueline mcp`, its tools, resources and
  prompts, `--beginner`, and what it will not do.

## Reference

- The `cueline` commands: `cueline --help`.
- [`cueline.json` key by key](https://cueline.maybesolutions.com/docs/cueline-json/), from the schema.
- [Packages and versions](https://cueline.maybesolutions.com/docs/architecture/).
- [The recording contract](contract/README.md): tests in any language, and what they write.
- [Architecture](architecture.md): the two halves, the packages and the repository.

## The project

- [Contributing](CONTRIBUTING.md)
- [Security](../.github/SECURITY.md)
- [Changelog](../CHANGELOG.md)
- [Third-party notices](../THIRD-PARTY-NOTICES.md)
