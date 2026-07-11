<p align="center">
  <img src="https://raw.githubusercontent.com/cirreum/.github/main/profile/cirreum-icon-transparent-002.png" width="140" alt="Cirreum" />
</p>

<h1 align="center">Cirreum Skills</h1>
<h4 align="center">Official AI coding skills for the Cirreum .NET framework</h4>

---

This repository is a [Claude Code](https://claude.com/claude-code) **plugin marketplace**. It
distributes **Skills** — focused, source-accurate references that teach an AI coding assistant
how to build applications with [Cirreum](https://github.com/cirreum). Point your assistant at
these and it writes idiomatic, compiling Cirreum code instead of guessing at the API.

Cirreum is a domain-first framework: you define your operations, validation, authorization, and
error handling once and run them across ASP.NET Core, Blazor WebAssembly, Azure Functions, and
background workers. That uniformity is exactly what makes it legible to an AI — these skills
capture the shape so your assistant can target it.

## What's inside

| Skill | Teaches |
| --- | --- |
| **cirreum** | The foundation — what a domain is, the operation → handler → `Result` shape, dispatch, validation, authorization, handler discovery, and host bootstrap. **Start here.** |
| **cirreum-persistence** | `IRepository<TEntity>` — entities, Cosmos DB, queries, paging, patch/partial update, soft-delete, batch, and testing with the in-memory provider. |

More track skills (authentication, messaging, Blazor WASM) will be added over time.

## Install (Claude Code plugin)

```
/plugin marketplace add cirreum/skills
/plugin install cirreum@cirreum-skills
```

The skills then load automatically when you're working on Cirreum code — no manual copying.

## Install (manual)

If you're not using the plugin system, copy any skill folder into your skills directory:

- Personal (all projects): `~/.claude/skills/<skill-name>/`
- Project (shared with a repo): `<repo>/.claude/skills/<skill-name>/`

Each skill is a self-contained folder with a `SKILL.md` (and optional `references/`).

## Using these with Codex, Cursor, and other assistants

The skills are packaged for Claude Code, but the knowledge is tool-neutral. For assistants that
read the cross-tool `AGENTS.md` convention (OpenAI Codex, Cursor, Gemini CLI, and others), copy
[`for-assistants/AGENTS.md`](for-assistants/AGENTS.md) into your project root — it's a condensed
Cirreum guide that links out to the full references. See
[`for-assistants/`](for-assistants/) for details.

## Versioning

These skills target **Cirreum v1.0** (packages on [nuget.org/profiles/cirreum](https://www.nuget.org/profiles/cirreum)).
They encode exact type names and signatures; when the framework releases a new major, the skills
are refreshed to match. Check a skill's header for the version it targets.

## Contributing

Found a name or signature that drifted from the shipped packages? Open an issue or PR. Accuracy
is the whole point — a skill that lies is worse than no skill.

## License

MIT. See [LICENSE](LICENSE).
