# Contributing to Cirreum Skills

Thanks for helping improve the Cirreum AI coding skills. This repository has one job:
teach an AI assistant to write **correct, compiling** Cirreum code. That makes accuracy the
entire point.

> **The rule: a skill that lies is worse than no skill.** Every type name, method signature,
> namespace, and base class in a skill must match the **shipped Cirreum packages** for the
> version the skill targets. If you can't verify a name against the published package (or its
> source), don't put it in a skill.

## Repository layout

```
.
├── .claude-plugin/
│   └── marketplace.json          # the plugin marketplace manifest
└── plugins/
    └── cirreum/
        ├── .claude-plugin/
        │   └── plugin.json        # the plugin manifest
        └── skills/
            ├── cirreum/           # foundation skill
            │   ├── SKILL.md
            │   └── references/    # progressive-disclosure detail
            └── cirreum-persistence/
                └── SKILL.md
```

A **skill** is a folder with a `SKILL.md` (YAML frontmatter + body) and, optionally, a
`references/` folder of deeper `.md` files linked by relative path from `SKILL.md`.

## Adding or changing a skill

1. **Verify against the real packages first.** Read the shipped Cirreum source or decompile the
   NuGet package. Confirm each interface name, generic arity, method signature, parameter name,
   and namespace before you write it down. Do not infer from memory or from older samples.
2. **Keep the mental model in one place.** The `cirreum` skill owns the domain concepts
   (operations, handlers, `Result`, discovery, hosting). Track skills (persistence, and future
   ones like authentication or messaging) assume it and cross-link up to it — they don't
   re-explain the basics.
3. **New track skill?** Create `plugins/cirreum/skills/<name>/SKILL.md`, add it to the plugin,
   and add a row to the README's "What's inside" table. A track earns its own skill only when it
   has a distinct trigger vocabulary *and* enough surface to bloat the hub; otherwise fold it into
   an existing skill's `references/`.
4. **Frontmatter.** `description` is required and is how the assistant decides when to load the
   skill — make it specific and trigger-rich. `name` is optional (defaults to the folder name).
5. **State the target version.** Each skill notes the Cirreum version it targets. When the
   framework ships a new major, refresh the skill and bump the note.
6. **Refresh the cross-tool adapter.** `for-assistants/AGENTS.md` is a condensed derivative of the
   skills for Codex/Cursor/etc. If you change a name or signature in a skill, update that file to
   match — the skills remain the single source of truth.

## Verifying a change

The honest test is to point a fresh assistant at **only** the skill files (not the framework
source) and have it scaffold a feature, then check the output against the real API. If it
guesses wrong, the skill has a gap — fix the skill, not just the output.

## Pull request checklist

- [ ] Every new/changed name is verified against the shipped package or its source.
- [ ] The skill states which Cirreum version it targets.
- [ ] Cross-links point to the right sibling skill; the hub still owns shared concepts.
- [ ] README "What's inside" table updated if a skill was added or renamed.
- [ ] `marketplace.json` / `plugin.json` still validate (both are JSON; `plugin validate .`).

## Known drift traps

These are real names that older docs/samples got wrong — do not reintroduce them:

| Wrong (do not use) | Correct |
| --- | --- |
| `IRequestHandler<T,R>` / `IAuthorizableRequest<T>` | `IOperationHandler<T,R>` / `IAuthorizableOperation<T>` |
| `IRepository.GetByIdAsync(id)` (nullable) | `GetAsync(id)` (throws on miss) / `FirstOrNullAsync(...)` (nullable) |
| `RuleFor(...).RequireRole<AdminRole>()` | `AuthorizerBase<T>` + `HasRole(ApplicationRoles.AppAdminRole)` |
| `Result<T>.Where(...)` | `Map` / `Then` / `Ensure` / `Match` / `Switch` |
| `ValidationException` / `ForbiddenException` | `BadRequestException` / `ForbiddenAccessException` |
