# AGENTS.md

Guidance for AI agents working in this repository.

## What this repo is

A [Claude Code](https://claude.com/claude-code) plugin marketplace of **Skills** that teach an
assistant to build applications with the [Cirreum](https://github.com/cirreum) .NET framework.
The content is prose and code examples, not a buildable project.

## The one rule

**Never invent a Cirreum API.** Every interface, base class, method signature, parameter name,
and namespace you write into a skill must be verified against the **shipped Cirreum packages**
(or their source) for the version the skill targets. If you cannot confirm a name, do not write
it. In this repo, a confidently-wrong name is the worst possible output — it makes the assistant
generate non-compiling code with full conviction.

When you're unsure, read the source or the decompiled package before editing. Do not rely on
training-data memory of "what Cirreum probably looks like," and do not copy names from older
sample projects (several are pinned to pre-rename packages).

## Where things live

- `plugins/cirreum/skills/cirreum/` — the **foundation** skill: domain concepts, the
  operation → handler → `Result` shape, discovery, hosting. `references/conventions.md` is the
  authoritative name/signature reference; `references/vertical-slice.md` is a full worked feature.
- `plugins/cirreum/skills/cirreum-persistence/` — `IRepository`, entities, Cosmos DB.
- `.claude-plugin/marketplace.json` and `plugins/cirreum/.claude-plugin/plugin.json` — manifests.

The `cirreum` skill owns shared concepts; track skills assume it. Don't duplicate the mental
model into every skill.

## Editing checklist

1. Verify names against the shipped package/source **before** writing them.
2. Keep `SKILL.md` lean; push depth into `references/*.md` (progressive disclosure).
3. Keep `description` frontmatter specific and trigger-rich — it's how the skill gets loaded.
4. Note the target Cirreum version in the skill.
5. If you add/rename a skill, update the README table and the plugin.
6. Validate the JSON manifests after any manifest change.

## Verifying your work

Point a fresh agent at **only** the skill files (forbid it from reading framework source) and
have it scaffold a feature. Audit the output against the real API. Any wrong guess is a skill
gap — fix the skill.

## Known drift traps (do not reintroduce)

`IOperationHandler` (not `IRequestHandler`) · `IAuthorizableOperation` (not `IAuthorizableRequest`)
· `GetAsync`/`FirstOrNullAsync` (not `GetByIdAsync`) · `AuthorizerBase<T>` + `HasRole(...)` (no
`RequireRole<T>()`, no `AdminRole` type) · `Map`/`Then`/`Ensure`/`Match`/`Switch` (no `.Where`) ·
`BadRequestException`/`ForbiddenAccessException` (no `ValidationException`/`ForbiddenException`).
