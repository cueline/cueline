# Security

## Reporting a vulnerability

Please do not open a public issue. Report it privately through GitHub: the repository's
**Security** tab → **Report a vulnerability**. Only the maintainers see the report, and the fix is
discussed there until a release carries it.

Say what you found, the version (`cueline --version`, or `npx --no-install cueline --version` in a TypeScript
project), and the smallest steps that show it.

## What counts

- A secret that leaves the machine or lands where it should not: a speech engine's API key (Azure,
  ElevenLabs, Google, OpenAI) in a log, an error message, a film, a guide, the cache or `.cueline/`.
- Something `Redact` or `look.redact` was told to cover that is still readable in a frame, a
  screenshot or a guide.
- Code that runs where it should not: a story, a `cueline.json` or an engine command that makes the
  tool run more than it says.

A secret your own story types on purpose into a page is not a vulnerability, but `cueline scan`
should find it in the film; if it does not, that is a bug worth reporting.
