---
name: cirreum
description: >
  The foundational reference for building applications on the Cirreum .NET framework — start
  here. Use this skill whenever writing, scaffolding, or explaining Cirreum application code:
  defining a domain (models, operations, validators, authorizers), writing Conductor operation
  handlers that return Result or Result<T>, wiring a Cirreum host (DomainApplication,
  Build<TMarker>, UseDefaultMiddleware, MapApiEndpoints, AddAuthentication, AddPersistence), or
  understanding how dispatch, validation, authorization, and handler discovery actually work.
  Trigger on questions like "what is a Cirreum domain", "how do I write a Cirreum handler",
  "how do operations/commands/queries work in Cirreum", "how do I define a validator or
  authorizer", "getting started with Cirreum", or when pointing an assistant at Cirreum to build
  an app. For Cosmos DB / IRepository specifics use the cirreum-persistence skill. This skill
  establishes the mental model the others assume.
---

# Cirreum — Framework Foundation

Cirreum is an opinionated .NET application framework. You define your **domain** once —
models, operations, validation, authorization — and run it across ASP.NET Core, Blazor
WebAssembly, Azure Functions, and background workers. Business logic never depends on the
host.

**Targets Cirreum v1.0** (packages on nuget.org/profiles/cirreum). The names and signatures
below match the shipped packages exactly.

This skill is the front door: the mental model, the exact contracts, and one complete compiling
feature. For data access, the companion **`cirreum-persistence`** skill covers
`IRepository<TEntity>`, entities, Cosmos DB, paging, patch, and soft-delete.

For a full worked example, read `references/vertical-slice.md`. For the exact
interface/base-class names, namespaces, and gotchas, read `references/conventions.md`. **Read
`references/conventions.md` before writing any Cirreum code** — several names that look obvious
are wrong (see "Common mistakes" below).

---

## What a domain is

A **domain** is the pure, host-agnostic core of a Cirreum application. It depends on nothing
but Cirreum contracts and FluentValidation. It contains four kinds of thing:

| Kind | What it is | Shape |
| --- | --- | --- |
| **Model** | The public data a consumer receives | `public sealed record Customer(string Id, string Name);` |
| **Operation** | An intent — a request to read or change state | `public record GetCustomer(string Id) : IAuthorizableOperation<Customer>;` |
| **Validator** | Shape/rule checks on an operation | `class GetCustomerValidator : AbstractValidator<GetCustomer>` |
| **Authorizer** | Who may run this operation | `class GetCustomerAuthorizer : AuthorizerBase<GetCustomer>` |

The domain does **not** contain handlers, entities, repositories, or endpoints — those are
infrastructure/host concerns that depend on the domain, never the reverse.

There is **one unified operation abstraction** — Cirreum does *not* split `ICommand` from
`IQuery`. Reads and writes are both `IOperation<T>` (or `IAuthorizableOperation<T>` when
they need authorization). "Command" and "query" are naming conventions, not types.

## The one shape

Every capability is: an **operation** (a record), a **handler** (returns a `Result`), and the
pipeline applies validation, authorization, logging, and caching around it.

```csharp
// 1. Operation (domain)
public record GetCustomer(string Id) : IAuthorizableOperation<Customer>;

// 2. Handler (infrastructure) — note the parameter is named `operation`
public sealed class GetCustomerHandler(IRepository<CustomerEntity> repository)
    : IOperationHandler<GetCustomer, Customer> {

    public async Task<Result<Customer>> HandleAsync(
        GetCustomer operation, CancellationToken cancellationToken) {

        var entity = await repository.FirstOrNullAsync(
            c => c.Id == operation.Id, includeDeleted: false, cancellationToken);

        return entity is not null
            ? entity.ToCustomer()                                   // implicit T -> Result<T>
            : Result<Customer>.Fail(new NotFoundException(operation.Id));
    }
}

// 3. Dispatch (any host)
var result = await dispatcher.DispatchAsync(new GetCustomer(id), cancellationToken);
```

You never register the handler, validator, or authorizer by hand. They are discovered by
assembly scanning and registered automatically (as **transient**) when the host builds.

## How a request flows

1. A host (endpoint, Blazor component, function) calls `IDispatcher.DispatchAsync(operation)`.
2. The Conductor pipeline runs intercepts in order: **Validation → Authorization → performance → caching**.
3. The matching `IOperationHandler` runs and returns `Result<T>`.
4. Any exception thrown inside the handler (or by a repository, e.g. `GetAsync` on a miss) is
   **caught by the pipeline and converted to `Result.Fail(ex)`** — the dispatcher never throws
   for domain failures. (Only `OutOfMemory`/`StackOverflow`/`ThreadAbort` and
   `OperationCanceledException` propagate.)
5. On the server, a `Result<T>` returned from a minimal-API endpoint is mapped to HTTP:
   success → 200, `NotFoundException` → 404, validation failure → 422, authorization failure → 403.

## Bootstrapping a server host

```csharp
using Cirreum.Runtime;   // DomainApplication, AddPersistence, MapApiEndpoints

var builder = DomainApplication.CreateBuilder(args);

builder.AddAuthentication();     // from Cirreum.Runtime.Authentication (opt-in track)
builder.AddPersistence();        // from Cirreum.Runtime.Persistence.* (config-driven)

await using var app = builder.Build<CustomerDomainMarker>();   // marker forces the domain assembly to load

app.UseDefaultMiddleware();

app.MapApiEndpoints("/api/v1", api => {
    api.MapGet("/customers/{id}", static (
        string id, IDispatcher dispatcher, CancellationToken ct) =>
            dispatcher.DispatchAsync(new GetCustomer(id), ct));
});

await app.RunAsync();
```

`Build<TMarker>()` does **not** scan the marker's assembly specially — it just guarantees that
assembly is loaded so the AppDomain-wide scanner can see the handlers/validators/authorizers in
it. Normal project references load everything else. See `references/conventions.md` for the full
discovery story.

## Common mistakes

These look right but are wrong — they will not compile:

| Looks right | Actually |
| --- | --- |
| `IRepository.GetByIdAsync(id)` returning a nullable | Method is **`GetAsync(id)`**, returns `ValueTask<TEntity>`, and **throws `NotFoundException`** on a miss. For a nullable lookup use `FirstOrNullAsync(predicate, …)`. |
| `RuleFor(c => c).RequireRole<AdminRole>()` | No `RequireRole<T>()` and no `AdminRole` type. Use `this.HasRole(ApplicationRoles.AppAdminRole)` / `HasAnyRole(...)` inside an `AuthorizerBase<T>`. |
| `Result<T>` has `.Where(...)` | No `.Where`. Combinators are `Map`, `Then`, `Ensure`, `Match`, `Switch`. |
| `new ValidationException(...)` / `ForbiddenException` | Neither exists. Use `BadRequestException`, `ForbiddenAccessException`, `UnauthenticatedAccessException`, `ConflictException`, `NotFoundException`. |
| `NotFoundException("not found")` as a message | Constructor takes **keys** (`params ReadOnlySpan<object>`), not a message: `new NotFoundException(id)`. |
| A validator base class from Cirreum | Validators derive from raw FluentValidation **`AbstractValidator<T>`**. |
| `IAuthorizableRequest<T>` / `IRequestHandler<T,R>` (seen in old samples) | Legacy pre-rename names. Current: **`IAuthorizableOperation<T>`** / **`IOperationHandler<T,R>`**. |
| Registering a handler with `services.AddScoped<...>()` | Never do this for handlers/validators/authorizers — they are auto-discovered. Handlers are transient. |
