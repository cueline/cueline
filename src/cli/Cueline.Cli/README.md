# Cueline.Cli

The cueline command line.

```
dotnet tool install -g Cueline.Cli
cueline init      # a project that already works
cueline doctor    # what this machine is missing
cueline render <assembly> <slug>
```

`install ffmpeg|browsers|piper` sets a machine up, `voices` lists and plays the voices, `stories` lists a
project's stories and `whats-new` films a release's changes. Also `describe`, `index`, `poster`, `scan`
(secrets in a finished film, Windows) and `mcp`, a Model Context Protocol server that lets an AI agent
write and check stories. `cueline --help` lists them.

See [the README](https://github.com/cueline/cueline).
