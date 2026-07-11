# Cirreum for other AI assistants

The Cirreum skills in this repo are packaged as a **Claude Code** plugin, but the *knowledge*
they contain is tool-neutral. This folder provides that knowledge in the cross-tool
[`AGENTS.md`](AGENTS.md) format, which **Codex, Cursor, Gemini CLI**, and other assistants read.

## How to use it

Copy [`AGENTS.md`](AGENTS.md) into the root of your Cirreum project (or merge it into your
existing `AGENTS.md`). Your assistant will then follow Cirreum's conventions and avoid the common
API mistakes. It links out to the full reference docs for depth.

Using **Claude Code**? You don't need this file — install the plugin instead:

```
/plugin marketplace add cirreum/skills
/plugin install cirreum@cirreum-skills
```

The plugin auto-loads the relevant skill only when you're working on Cirreum code, which is
lighter than an always-on `AGENTS.md`.

## Note for maintainers

[`AGENTS.md`](AGENTS.md) here is a **condensed derivative** of the skills under
`plugins/cirreum/skills/`. When you change a skill's facts, refresh this file to match — the
skills remain the single source of truth.
