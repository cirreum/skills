# Compile Guard

A minimal, **compiling** Cirreum application that mirrors the code in the `cirreum` skill's
[vertical slice](../../plugins/cirreum/skills/cirreum/references/vertical-slice.md). CI
([`compile-guard.yml`](../../.github/workflows/compile-guard.yml)) builds it against the **real,
published Cirreum NuGet packages** on every push and once a week.

This is the durable enforcement behind *"a skill that lies is worse than none"*: the documented
code is **proven to compile**, not just eyeballed. It has already caught real doc bugs (e.g. a
wrong namespace for `MapApiEndpoints`).

## What a red build means

1. A change to this sample (or the skill examples it mirrors) uses an API that isn't real, **or**
2. a newer Cirreum package changed the API surface — each package floats within its major (`1.*`, `2.*`),
   so the weekly build tracks the latest release.

Either way, the skill docs need updating.

## What it mirrors

The `Customer` feature from the vertical slice, across three projects:

- **Sample.Domain** — `Customer` model; `GetCustomer` query, `CreateCustomer` and
  `UpdateCustomerName` commands, each with its validator + authorizer; a domain marker.
- **Sample.Infrastructure** — `CustomerEntity`, mapping, and the three operation handlers
  (including a partial-update/patch handler).
- **Sample.Server** — `Program.cs` bootstrap and the GET / POST / PATCH endpoints.

## Keeping it in sync

When you change a code example in a skill, mirror the change here (and vice versa) — see
[`CONTRIBUTING.md`](../../CONTRIBUTING.md). The sample is the canonical, compiler-checked copy;
the skill markdown is the readable view of the same code.

## Run locally

```
dotnet build samples/CompileGuard/CompileGuard.slnx
```

Requires the .NET 10 SDK and access to nuget.org.
