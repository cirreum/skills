# Cirreum Conventions & Interface Reference

Exact type names, namespaces, and signatures for **Cirreum v1.0**. Every name here matches the
shipped packages on nuget.org/profiles/cirreum. Several names are easy to guess wrong — the
tables below are the authoritative spelling.

---

## Namespaces cheat-sheet

| You need | `using` |
| --- | --- |
| `IOperation`, `IOperation<T>`, `IOperationHandler`, `IDispatcher`, `IConductor` | `Cirreum.Conductor` |
| `IAuthorizableOperation`, `IAuthorizableOperation<T>` and owner/self grant markers | `Cirreum.Authorization.Operations` |
| `Result`, `Result<T>` | `Cirreum` |
| `NotFoundException`, `BadRequestException`, … | `Cirreum.Exceptions` |
| `AuthorizerBase<T>`, `Role`, `ApplicationRoles`, `AuthorizationContext<T>` | `Cirreum.Authorization` |
| `AbstractValidator<T>` (validators) | `FluentValidation` |
| `IRepository<T>`, `IEntity`, `BaseEntity`, `Entity`, `SoftDeleteEntity`, `[Container]`, `[PartitionKeyPath]` | `Cirreum.Persistence` |
| `DomainApplication`, `DomainApplicationBuilder` | `Cirreum.Runtime` |
| `MapApiEndpoints` (endpoint mapping) | `Cirreum.Runtime.Extensions` |
| `AddAuthentication(...)` | `Microsoft.Extensions.Hosting` |
| `AddPersistence()` | `Microsoft.AspNetCore.Hosting` |

---

## Operations (the request records)

One unified abstraction — **no `ICommand` / `IQuery`**. Namespace `Cirreum.Conductor` for the
base markers, `Cirreum.Authorization.Operations` for the authorizable ones.

```csharp
public interface IBaseOperation : IDomainObject;
public interface IOperation : IBaseOperation;                       // void-returning
public interface IOperation<out TResultValue> : IBaseOperation;     // value-returning

// authorizable variants (route through the authorization pipeline):
public interface IAuthorizableOperation : IAuthorizableOperationBase, IOperation;
public interface IAuthorizableOperation<out TResultValue>
    : IAuthorizableOperationBase, IOperation<TResultValue>;
```

- Put `IOperation<T>` on a record for an operation that needs **no** authorization.
- Put `IAuthorizableOperation<T>` when it does (this is the common case; it also satisfies the
  `IAuthorizableObject` constraint your authorizer needs).
- Grant/ownership markers exist for row-level rules: `IOwnerMutateOperation<T>`,
  `IOwnerLookupOperation<T>`, `IOwnerSearchOperation<T>`, `ISelfMutateOperation<T>`,
  `ISelfLookupOperation<T>` (namespace `Cirreum.Authorization.Operations`). Mutate = write,
  Lookup/Search = read. Use plain `IAuthorizableOperation<T>` unless you specifically need grants.

Operations are records by convention (immutable intent). A void operation implements the
non-generic `IAuthorizableOperation` / `IOperation`.

## Handlers

Namespace `Cirreum.Conductor`. Name is `IOperationHandler` (not `ICommandHandler`/`IQueryHandler`).

```csharp
public interface IOperationHandler<in TOperation>
    where TOperation : IOperation {
    Task<Result> HandleAsync(TOperation operation, CancellationToken cancellationToken = default);
}

public interface IOperationHandler<in TOperation, TResultValue>
    where TOperation : IOperation<TResultValue> {
    Task<Result<TResultValue>> HandleAsync(TOperation operation, CancellationToken cancellationToken = default);
}
```

- Method is `HandleAsync`; the parameter is named **`operation`**.
- Handlers live in the **infrastructure/host** layer, never the domain. They may inject
  repositories and other services via primary constructors.
- Exactly one handler per operation type.

## Dispatch

Namespace `Cirreum.Conductor`.

```csharp
public interface IDispatcher {
    Task<Result> DispatchAsync<TOperation>(TOperation request, CancellationToken ct = default)
        where TOperation : IOperation;                             // void
    Task<Result<TResultValue>> DispatchAsync<TResultValue>(
        IOperation<TResultValue> request, CancellationToken ct = default);   // value
}

public interface IConductor : IDispatcher, IPublisher { }          // dispatch + notification publish
```

Inject `IDispatcher` (or `IConductor`) into endpoints, components, functions, workers.

## Discovery & registration — you do not wire these by hand

At host build, `AddDomainServices` runs an assembly scanner that enumerates every
**already-loaded, non-excluded** assembly in the AppDomain and reflection-registers:

- `IOperationHandler<>` / `IOperationHandler<,>` → **transient**
- `IDomainEventHandler<>` → transient
- `IValidator<>` (FluentValidation validators, excluding authorizers) → transient
- `IAuthorizer<>` (your `AuthorizerBase<T>` subclasses) → transient
- `IAuthorizationConstraint`, `IPolicyValidator` → transient

Consequences:
- **Never** write `services.AddScoped<IOperationHandler<...>, ...>()`. Just define the concrete
  public class; it's found automatically.
- The only requirement is that the type's assembly is **loaded**. Project references load it.
  `Build<TMarker>()` / `AddAssemblyContaining<T>()` exist solely to force-load an assembly that
  nothing else references (e.g. a plugin). Pass any type from your domain assembly as the marker.
- You still hand-register ordinary infrastructure services (`builder.Services.AddScoped<IOrderService, OrderService>()`).

## Result & Result<T>

Both are `readonly struct`, namespace `Cirreum`.

```csharp
Result.Success                       // PROPERTY (non-generic success)
Result.Fail(exception)               // method
Result<T>.Success(value)             // METHOD (generic success) — throws if value is null
Result<T>.Fail(exception)            // method
Result.From(value)                   // -> Result<T>

// implicit conversions on Result<T>:
Result<T>  <-  T          (value   => Success)
Result<T>  <-  Exception  (ex      => Fail)
```

Note the asymmetry: non-generic success is the **property** `Result.Success`; generic success is
the **method** `Result<T>.Success(value)`.

Combinators (instance methods on `Result<T>`): `Map`, `Then`, `Ensure`, `Match`, `Switch`
(+ `OnSuccess`, `OnFailure`, `Inspect`, `TryGetValue`, `TryGetError`, `Deconstruct`). Async
variants are extension methods named `...Async` (return `ValueTask`) and `...AsyncTask` (return
`Task`), e.g. `MapAsync`, `ThenAsyncTask`, `MatchAsync`.

- **There is no `.Where`** on Result. `Where` exists only on `Optional<T>`.
- Non-generic `Result` has **no `Ensure`** (only `Result<T>` does).

```csharp
public TOut Match<TOut>(Func<T, TOut> onSuccess, Func<Exception, TOut> onFailure);
public void Switch(Action<T> onSuccess, Action<Exception> onFailure, Action<Exception>? onCallbackError = null);
```

The failure branch always carries a plain `System.Exception` (not an `Error`/`ProblemDetails`
type). Cirreum's exceptions are the values placed on that branch.

## Exceptions

Namespace `Cirreum.Exceptions`. All derive from `System.Exception`. Use these to fail a `Result`.

| Class | Constructor | HTTP (server) |
| --- | --- | --- |
| `NotFoundException` | `NotFoundException(params ReadOnlySpan<object> keys)` — pass the id/keys, **not** a message | 404 |
| `BadRequestException` | `()`, `(string message)` | 400 |
| `AlreadyExistsException` | `()`, `(string message)`, `(string, Exception)` | 409 |
| `ConflictException` | `(string message)` | 409 |
| `ConcurrencyException` | `()`, `(string entityId)` (id is wrapped into a message) | 409 |
| `ForbiddenAccessException` | `(string message)` | 403 |
| `UnauthenticatedAccessException` | `(string message)` | 401 |
| `ApiException` | `(ExceptionModel model)` | per model |

**Do not use** `ValidationException` (does not exist — validation failures are produced by the
pipeline from FluentValidation), `ForbiddenException` (it's `ForbiddenAccessException`), or
`UnauthorizedException` (it's `UnauthenticatedAccessException`).

`NotFoundException` implements `IErrorState` and serializes its keys, so throwing it (or failing
with it) round-trips cleanly through the `Result` pipeline.

## Validators

Derive from raw FluentValidation `AbstractValidator<TOperation>` (namespace `FluentValidation`).
There is **no** Cirreum-specific validator base.

```csharp
using FluentValidation;

public sealed class CreateCustomerValidator : AbstractValidator<CreateCustomer> {
    public CreateCustomerValidator() {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.TenantId).NotEmpty();
    }
}
```

The pipeline runs the validator before the handler; a failure short-circuits to a failed
`Result` (→ 422 on the server). You may co-locate a validator in the same file as its operation.

## Authorizers

Base class `AuthorizerBase<TAuthorizableObject>`, namespace `Cirreum.Authorization`. It derives
from `AbstractValidator<AuthorizationContext<T>>`, so rules run over an `AuthorizationContext<T>`
wrapper — **not** the operation directly.

```csharp
using Cirreum.Authorization;

public sealed class CreateCustomerAuthorizer : AuthorizerBase<CreateCustomer> {
    public CreateCustomerAuthorizer() {
        this.HasAnyRole(ApplicationRoles.AppAdminRole, ApplicationRoles.AppManagerRole);
    }
}
```

Protected helper methods (the real API — there is **no** `RequireRole<T>()`):

- `HasRole(Role role)`
- `HasAnyRole(params Role[] roles)`
- `HasAllRoles(params Role[] roles)`
- `HasTwoOrMoreRoles()`
- `HasClaim(string claimType, string claimValue)`
- Grant gating: `WhenRequiresGrant` / `WhenRequiresAnyGrant` / `WhenRequiresAllGrants` (and
  `Unless...` variants), each returning a chainable `IConditionBuilder` with `.Otherwise(...)`.

For custom rules you can still call `RuleFor(...)`, but the target is the context:
`context.AuthorizableObject` (the operation), `context.UserState` / `context.ApplicationUser` /
`context.UserId` (the caller — there is **no** `.User` or `.Resource` property), and
`context.EffectiveRoles`.

Exactly one authorizer per authorizable object type. Only operations marked
`IAuthorizableOperation[<T>]` are routed through authorization; a plain `IOperation<T>` skips it.

> Legacy note: older sample code uses `AuthorizationValidatorBase<T>` and `IAuthorizableRequest<T>`
> / `IRequestHandler<T,R>`. Those are **pre-rename names from an earlier package** and do not
> exist in v1.0. Use `AuthorizerBase<T>`, `IAuthorizableOperation<T>`, `IOperationHandler<T,R>`.

## Roles

A role is a `Role` value object (namespace `Cirreum.Authorization`), format `{namespace}:{name}`,
**not** a marker type. Built-ins are static readonly instances on `ApplicationRoles`:
`AppUserRole`, `AppInternalRole`, `AppAgentRole`, `AppManagerRole`, `AppAdminRole`, `AppSystemRole`.

Custom roles: implement `IRoleDefinitionProvider` (`static abstract Role[] Roles { get; }` and a
`RoleHierarchy`); it is discovered by scanning, same as everything else.

## Entities (persistence shape)

Distinct from Models. Must implement `IEntity`; in practice inherit an abstract base **record**
(namespace `Cirreum.Persistence`):

- `BaseEntity` — `Id` (auto Guid v7), `EntityType`, `PartitionKey`.
- `Entity : BaseEntity` — adds etag (`IEtagEntity`), TTL, audit fields. Default choice.
- `SoftDeleteEntity : Entity` — adds `IsDeleted`/restore; queries filter soft-deleted unless `includeDeleted: true`.

Declare the container and partition key with attributes, and override `GetPartitionKeyValue()`:

```csharp
[Container("customers")]
[PartitionKeyPath("/tenantId")]
public record CustomerEntity : SoftDeleteEntity {
    [JsonPropertyName("tenantId")]
    public string TenantId { get; init; } = "";
    public string Name { get; set; } = "";

    protected override string GetPartitionKeyValue() => this.TenantId;   // must match /tenantId
}
```

You can declare an entity either with `init`/`set` properties (as above — pairs naturally with an
object-initializer in the create handler) or as a positional-constructor record (as the
`cirreum-persistence` skill shows — `public record OrderEntity(string CustomerId, …) : Entity`).
Both compile; pick per how your create handler constructs it. Use `Entity` by default;
`SoftDeleteEntity` only when you need soft-delete/restore.

Repository read/write specifics (paging, patch, batch, the full `IRepository<T>` surface) live in
the **`cirreum-persistence`** skill. Key facts for handlers:

- `GetAsync(id, ct)` → `ValueTask<TEntity>`, **throws `NotFoundException`** on a miss.
- `FirstOrNullAsync(predicate, includeDeleted, ct)` → `ValueTask<TEntity?>` (the nullable lookup).
- `CreateAsync(entity, ct)` → `ValueTask<TEntity>` (the persisted entity).
- `UpdateAsync`, `UpdatePartialAsync`, `DeleteAsync` (soft-delete by default), `QueryAsync`, `PageAsync`, etc.

## The "not found" idiom

Because the pipeline converts thrown exceptions to `Result.Fail`, both patterns work:

```csharp
// (a) No-throw (preferred — don't throw for expected domain failures):
var entity = await repository.FirstOrNullAsync(c => c.Id == operation.Id, includeDeleted: false, ct);
return entity is not null ? entity.ToCustomer()
                          : Result<Customer>.Fail(new NotFoundException(operation.Id));

// (b) Throw-and-capture (terser; GetAsync throws, pipeline turns it into Result.Fail -> 404):
var entity = await repository.GetAsync(operation.Id, ct);   // throws NotFoundException on miss
return entity.ToCustomer();
```

Prefer (a) in handlers you write; (b) is legitimate and relies on the documented pipeline behavior.

## Hosting reference

- `DomainApplication.CreateBuilder(args)` → `DomainApplicationBuilder` (namespace `Cirreum.Runtime`).
- `builder.Build<TMarker>()` → `DomainApplication` (`IAsyncDisposable`; use `await using`).
- `app.UseDefaultMiddleware()` wires, in order: exception handler → forwarded headers → static
  files → routing → request timeouts → CORS → authentication → authorization → invocation
  context → output cache.
- `app.MapApiEndpoints(prefix, api => { ... })` (namespace `Cirreum.Runtime.Extensions`) — `api` is a standard ASP.NET Core
  `RouteGroupBuilder`; use `api.MapGet/MapPost/MapPut/MapPatch/MapDelete`. A returned `Result`/`Result<T>`
  is auto-mapped to HTTP by a group filter. Opt out per-endpoint with `.WithoutResultFilter()`.
- `builder.AddAuthentication(configure?, authentication?)` — from the separate
  `Cirreum.Runtime.Authentication` package; returns an `AuthorizationBuilder` for `.AddPolicy(...)`.
  Idempotent (throws if called twice).
- `builder.AddPersistence()` — config-driven (appsettings); or `builder.AddCosmosDb(serviceKey, settings, ...)`
  for explicit wiring. Cosmos repository lifetime is `Scoped` (Singleton is rejected).

## The application user

The **application user** is the app's own per-caller record — a class implementing
`IApplicationUser` (`IsEnabled`, `Roles`; add `IOwnedApplicationUser` for an `OwnerId`
dimension). It is resolved per authenticated caller and surfaces as
`context.ApplicationUser` in authorizers and `IUserState.GetApplicationUser<TUser>()`
everywhere else. A record reporting `IsEnabled = false` is denied by the authorization
pipeline's preflight gate on **every** authorizable operation.

**Server side** — implement `IApplicationUserResolver` (load the record from your store by
external user id) and register it on the authentication builder:

```csharp
builder.AddAuthentication(auth => {
    auth.AddApplicationUserResolver<MyUserResolver>();
});
```

That registration also auto-maps the framework's bootstrap endpoint,
`GET /_cirreum/application-user` — no `Map*` call to make. It returns the **caller's own**
record, requires authentication and nothing else (it never dispatches through the operation
pipeline, so even a disabled caller receives the record saying so), and returns `204` for a
caller with no record. The resolver's return type crosses the wire to the browser — treat it
as a client-facing contract and return only what a client may see.

**Blazor WebAssembly side** — do **not** write a client-side resolver. Register the user type
and the server's base URI; the framework fetches the record from the bootstrap endpoint during
initialization (riding the standard remote-service token pipeline):

```csharp
builder.AddAuthentication(auth => {
    auth.AddApplicationUser<MyUser>(new Uri("https://api.example.com/"));  // Msal/Oidc builders
});
// or directly: builder.AddApplicationUser<MyUser>(serviceUri);
```

`MyUser` must be (or deserialize from) the type the server resolver returns. A `204` maps to a
null application user — "no record" and "disabled record" are distinct states, and the router
renders `NotProvisioned` vs `Disabled` accordingly.

**Routing states** — `AppRouteView` (namespace `Cirreum.Components`; the drop-in replacement
for `AuthorizeRouteView` inside the `Router`'s `<Found>` block) drives its state machine off
the registration above. All four fragments are optional — built-in defaults render otherwise:

```razor
<AppRouteView RouteData="@routeData" DefaultLayout="@typeof(MainLayout)">
    <NotProvisioned> @* authenticated, but no application account (the endpoint's 204) *@ </NotProvisioned>
    <Disabled>       @* account exists but IsEnabled is false *@ </Disabled>
    <NotAuthorized>  @* authenticated, but lacks the route's authorization policy *@ </NotAuthorized>
    <Authorizing>    @* while route authorization resolves *@ </Authorizing>
</AppRouteView>
```

The state fragments use **bare state names** (Blazor's `Authorized`/`NotFound` idiom) —
`NotAuthorized` and `Authorizing` match the `AuthorizeRouteView` parameters they forward to.
There are no `...Content`-suffixed variants. Inside a fragment, read the typed user through
live state: `@inject IUserState` + `UserState.GetApplicationUser<MyUser>()`.

> Legacy note: client-side `AddApplicationUserResolver<TResolver>()` (on the client builder and
> the Msal/Oidc wrappers) was **removed** in `Cirreum.Runtime.Wasm` 2.0.0. A client-side
> resolver called the app's own authorizable operations, so a disabled caller could never
> receive the record meant to tell them so. Only the server-side registration survives.

## Write endpoints & partial updates

`api.MapPost/MapPut/MapPatch/MapDelete` all work (standard ASP.NET Core routing). Two common shapes:

- **Whole operation from the body** — the request record binds directly:
  `api.MapPost("/products", (CreateProduct command, IDispatcher d, CancellationToken ct) => d.DispatchAsync(command, ct))`.
- **Route id + body fields** — bind a small request DTO from the body and combine it with the route
  parameter into the operation:

```csharp
public sealed record UpdatePriceRequest(decimal Price, string? Etag = null);

api.MapPatch("/products/{id}/price", static (
    string id, UpdatePriceRequest body, IDispatcher dispatcher, CancellationToken ct) =>
        dispatcher.DispatchAsync(new UpdateProductPrice(id, body.Price, body.Etag), ct));
```

The handler patches only the changed field:

```csharp
public sealed class UpdateProductPriceHandler(IRepository<ProductEntity> repository)
    : IOperationHandler<UpdateProductPrice> {

    public async Task<Result> HandleAsync(UpdateProductPrice operation, CancellationToken ct) {
        await repository.UpdatePartialAsync(
            operation.ProductId,
            patch => patch.Set(p => p.Price, operation.Price),
            operation.Etag,                      // null -> skip the optimistic-concurrency check
            ct);
        return Result.Success;
    }
}
```

`UpdatePartialAsync` (like `GetAsync`) **throws `NotFoundException` when the id doesn't exist**, and
`ConcurrencyException` on an etag mismatch — both are caught by the pipeline and mapped to 404 / 409,
so you don't need a read-first existence guard. To let clients supply an etag on the next write,
surface the entity's `Etag` on your mapped model/DTO.
