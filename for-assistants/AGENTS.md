# Cirreum — guidance for AI coding assistants

Copy this file into your project root as `AGENTS.md` (or merge it into your existing one) so your
assistant writes correct, compiling code for the [Cirreum](https://github.com/cirreum) .NET
framework. Read by Codex, Cursor, Gemini CLI, and other tools that honor `AGENTS.md`.

> **Targets Cirreum v1.0.** These names match the shipped packages. Do not guess Cirreum APIs from
> memory or from older sample projects — several samples use pre-rename names. When unsure, consult
> the full references linked at the bottom.

## Mental model

Cirreum is domain-first: define your operations, validation, authorization, and error handling
once, then run them across ASP.NET Core, Blazor WebAssembly, Azure Functions, and workers. A
**domain** is pure (depends only on Cirreum contracts + FluentValidation) and holds four kinds of
thing:

- **Model** — public data: `public sealed record Customer(string Id, string Name);`
- **Operation** — an intent (read or write): `public record GetCustomer(string Id) : IAuthorizableOperation<Customer>;`
- **Validator** — `public sealed class GetCustomerValidator : AbstractValidator<GetCustomer>`
- **Authorizer** — `public sealed class GetCustomerAuthorizer : AuthorizerBase<GetCustomer>`

There is **one unified operation abstraction** — Cirreum has **no `ICommand`/`IQuery`**. Reads and
writes are both `IOperation<T>` (or `IAuthorizableOperation<T>` when they need authorization).
Handlers and entities live in infrastructure/host layers, never in the domain.

## The one shape

```csharp
// Operation (domain)
public record GetCustomer(string Id) : IAuthorizableOperation<Customer>;   // using Cirreum.Authorization.Operations;

// Handler (infrastructure) — parameter is named `operation`, returns Result<T>
public sealed class GetCustomerHandler(IRepository<CustomerEntity> repository)
    : IOperationHandler<GetCustomer, Customer> {                            // using Cirreum.Conductor;

    public async Task<Result<Customer>> HandleAsync(
        GetCustomer operation, CancellationToken cancellationToken) {

        var entity = await repository.FirstOrNullAsync(
            c => c.Id == operation.Id, includeDeleted: false, cancellationToken);

        return entity is not null
            ? entity.ToCustomer()                                    // implicit T -> Result<T>
            : Result<Customer>.Fail(new NotFoundException(operation.Id));
    }
}

// Dispatch (any host)
var result = await dispatcher.DispatchAsync(new GetCustomer(id), cancellationToken);
```

Handlers, validators, and authorizers are **auto-discovered by assembly scanning and registered
transient** when the host builds. **Never** hand-register them with `services.AddScoped<...>()`.

## Failures & not-found

The dispatch pipeline **catches thrown exceptions and converts them to `Result.Fail`** (mapped by
the server to 404 / 422 / 403). Prefer no-throw handlers: use `FirstOrNullAsync` + explicit
`Result<T>.Fail(new NotFoundException(id))`. Fail with `Cirreum.Exceptions` types:
`NotFoundException` (takes keys, **not** a message string), `BadRequestException`,
`ForbiddenAccessException`, `UnauthenticatedAccessException`, `ConflictException`.

## Server bootstrap

```csharp
using Cirreum.Runtime;
using Cirreum.Runtime.Extensions;   // MapApiEndpoints

var builder = DomainApplication.CreateBuilder(args);
builder.AddAuthentication();     // Cirreum.Runtime.Authentication
builder.AddPersistence();        // Cirreum.Runtime.Persistence.* (config-driven)

await using var app = builder.Build<MyDomainMarker>();   // marker forces the domain assembly to load
app.UseDefaultMiddleware();
app.MapApiEndpoints("/api/v1", api => {
    api.MapGet("/customers/{id}", static (string id, IDispatcher d, CancellationToken ct) =>
        d.DispatchAsync(new GetCustomer(id), ct));
});
await app.RunAsync();
```

Endpoints return `Task<Result<T>>` directly; a group filter maps the result to HTTP.

## Do NOT use these (common wrong guesses)

| Wrong | Correct |
| --- | --- |
| `IRepository.GetByIdAsync(id)` (nullable) | `GetAsync(id)` (throws on miss) / `FirstOrNullAsync(predicate, includeDeleted, ct)` (nullable) |
| `RuleFor(c => c).RequireRole<AdminRole>()` | `AuthorizerBase<T>` + `this.HasRole(ApplicationRoles.AppAdminRole)` / `HasAnyRole(...)` |
| `Result<T>.Where(...)` | `Map` / `Then` / `Ensure` / `Match` / `Switch` |
| `new ValidationException(...)` / `ForbiddenException` | `BadRequestException` / `ForbiddenAccessException` |
| `new NotFoundException("message")` | `new NotFoundException(id)` (constructor takes keys) |
| a Cirreum validator base class | raw FluentValidation `AbstractValidator<T>` |
| `IRequestHandler<T,R>` / `IAuthorizableRequest<T>` | `IOperationHandler<T,R>` / `IAuthorizableOperation<T>` |
| `services.AddScoped<IOperationHandler<...>, ...>()` | nothing — handlers are auto-discovered (transient) |

## Namespaces

`Cirreum.Conductor` (operations, handlers, dispatcher) · `Cirreum.Authorization.Operations`
(`IAuthorizableOperation<T>`) · `Cirreum` (`Result`) · `Cirreum.Exceptions` · `Cirreum.Authorization`
(`AuthorizerBase`, `Role`, `ApplicationRoles`) · `FluentValidation` (validators) · `Cirreum.Persistence`
(`IRepository`, `Entity`, `[Container]`, `[PartitionKeyPath]`) · `Cirreum.Runtime` (`DomainApplication`) ·
`Cirreum.Runtime.Extensions` (`MapApiEndpoints`).

## Full references

For depth beyond this summary, read the source-accurate skill docs:

- **Conventions** (exact names, signatures, discovery, exceptions): <https://github.com/cirreum/skills/blob/main/plugins/cirreum/skills/cirreum/references/conventions.md>
- **Vertical slice** (a complete feature across all layers): <https://github.com/cirreum/skills/blob/main/plugins/cirreum/skills/cirreum/references/vertical-slice.md>
- **Persistence** (`IRepository`, entities, Cosmos, paging, patch): <https://github.com/cirreum/skills/blob/main/plugins/cirreum/skills/cirreum-persistence/SKILL.md>
