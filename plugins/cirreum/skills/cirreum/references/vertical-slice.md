# Cirreum Vertical Slice — a complete feature

One feature (`Customer`) across all three layers: **Domain** (pure), **Infrastructure**
(handlers + entities), **Host** (endpoints + bootstrap). Every `using` is shown. All names
target **Cirreum v1.0**. Copy this as the template for a new feature.

Project graph: `Host → Infrastructure → Domain`. The Domain references only Cirreum contracts and
FluentValidation. Nothing references back down.

---

## Domain layer (`MyApp.Domain`)

Pure contracts. No handlers, no entities, no infrastructure types.

### `Models/Customer.cs`

```csharp
namespace MyApp.Domain.Customers;

public sealed record Customer(string Id, string Name, string TenantId);
```

### `Queries/GetCustomer.cs`

Operation + its validator + its authorizer, co-located (co-locating a command/query with its
validator and authorizer in one file is idiomatic).

```csharp
using Cirreum.Authorization;
using Cirreum.Authorization.Operations;
using FluentValidation;

namespace MyApp.Domain.Customers;

public sealed record GetCustomer(string Id) : IAuthorizableOperation<Customer>;

public sealed class GetCustomerValidator : AbstractValidator<GetCustomer> {
    public GetCustomerValidator() {
        RuleFor(x => x.Id).NotEmpty();
    }
}

public sealed class GetCustomerAuthorizer : AuthorizerBase<GetCustomer> {
    public GetCustomerAuthorizer() {
        this.HasRole(ApplicationRoles.AppUserRole);
    }
}
```

### `Commands/CreateCustomer.cs`

Returns the new id (`IAuthorizableOperation<string>`).

```csharp
using Cirreum.Authorization;
using Cirreum.Authorization.Operations;
using FluentValidation;

namespace MyApp.Domain.Customers;

public sealed record CreateCustomer(string Name, string TenantId) : IAuthorizableOperation<string>;

public sealed class CreateCustomerValidator : AbstractValidator<CreateCustomer> {
    public CreateCustomerValidator() {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.TenantId).NotEmpty();
    }
}

public sealed class CreateCustomerAuthorizer : AuthorizerBase<CreateCustomer> {
    public CreateCustomerAuthorizer() {
        this.HasAnyRole(ApplicationRoles.AppAdminRole, ApplicationRoles.AppManagerRole);
    }
}
```

### `Commands/UpdateCustomerName.cs`

A void operation that patches a single field. `Etag` is an optional optimistic-concurrency token.

```csharp
using Cirreum.Authorization;
using Cirreum.Authorization.Operations;
using FluentValidation;

namespace MyApp.Domain.Customers;

public sealed record UpdateCustomerName(string Id, string Name, string? Etag = null)
    : IAuthorizableOperation;

public sealed class UpdateCustomerNameValidator : AbstractValidator<UpdateCustomerName> {
    public UpdateCustomerNameValidator() {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
    }
}

public sealed class UpdateCustomerNameAuthorizer : AuthorizerBase<UpdateCustomerName> {
    public UpdateCustomerNameAuthorizer() {
        this.HasAnyRole(ApplicationRoles.AppAdminRole, ApplicationRoles.AppManagerRole);
    }
}
```

### `DomainMarker.cs`

Any type in this assembly works as the build marker; a dedicated one is clearest.

```csharp
namespace MyApp.Domain;

public sealed class CustomerDomainMarker;
```

---

## Infrastructure layer (`MyApp.Infrastructure`)

Handlers, the persistence entity, and mapping. Depends on `MyApp.Domain`.

### `Entities/CustomerEntity.cs`

```csharp
using System.Text.Json.Serialization;
using Cirreum.Persistence;

namespace MyApp.Infrastructure.Customers;

[Container("customers")]
[PartitionKeyPath("/tenantId")]
public record CustomerEntity : SoftDeleteEntity {
    [JsonPropertyName("tenantId")]
    public string TenantId { get; init; } = "";
    public string Name { get; set; } = "";

    protected override string GetPartitionKeyValue() => this.TenantId;
}
```

### `Customers/CustomerMappings.cs`

Entities and Models are deliberately separate; map explicitly.

```csharp
using MyApp.Domain.Customers;

namespace MyApp.Infrastructure.Customers;

public static class CustomerMappings {
    public static Customer ToCustomer(this CustomerEntity e) =>
        new(e.Id, e.Name, e.TenantId);
}
```

### `Handlers/GetCustomerHandler.cs`

```csharp
using Cirreum;
using Cirreum.Conductor;
using Cirreum.Exceptions;
using Cirreum.Persistence;
using MyApp.Domain.Customers;

namespace MyApp.Infrastructure.Customers;

public sealed class GetCustomerHandler(IRepository<CustomerEntity> repository)
    : IOperationHandler<GetCustomer, Customer> {

    public async Task<Result<Customer>> HandleAsync(
        GetCustomer operation, CancellationToken cancellationToken) {

        var entity = await repository.FirstOrNullAsync(
            c => c.Id == operation.Id, includeDeleted: false, cancellationToken);

        return entity is not null
            ? entity.ToCustomer()                                    // implicit T -> Result<Customer>
            : Result<Customer>.Fail(new NotFoundException(operation.Id));
    }
}
```

### `Handlers/CreateCustomerHandler.cs`

```csharp
using Cirreum;
using Cirreum.Conductor;
using Cirreum.Persistence;
using MyApp.Domain.Customers;

namespace MyApp.Infrastructure.Customers;

public sealed class CreateCustomerHandler(IRepository<CustomerEntity> repository)
    : IOperationHandler<CreateCustomer, string> {

    public async Task<Result<string>> HandleAsync(
        CreateCustomer operation, CancellationToken cancellationToken) {

        var entity = new CustomerEntity {
            Name = operation.Name,
            TenantId = operation.TenantId,
        };

        var created = await repository.CreateAsync(entity, cancellationToken);
        return created.Id;                                           // implicit string -> Result<string>
    }
}
```

### `Handlers/UpdateCustomerNameHandler.cs`

A partial update (patch) — writes only the changed field.

```csharp
using Cirreum;
using Cirreum.Conductor;
using Cirreum.Persistence;
using MyApp.Domain.Customers;

namespace MyApp.Infrastructure.Customers;

public sealed class UpdateCustomerNameHandler(IRepository<CustomerEntity> repository)
    : IOperationHandler<UpdateCustomerName> {

    public async Task<Result> HandleAsync(
        UpdateCustomerName operation, CancellationToken cancellationToken) {

        await repository.UpdatePartialAsync(
            operation.Id,
            patch => patch.Set(c => c.Name, operation.Name),
            operation.Etag,                      // null -> skip the optimistic-concurrency check
            cancellationToken);

        return Result.Success;
    }
}
```

`UpdatePartialAsync` throws `NotFoundException` if the id doesn't exist (and `ConcurrencyException`
on an etag mismatch); the pipeline maps those to 404 / 409, so no read-first guard is needed.

No DI registration for the handlers, validators, or authorizers — they are discovered by
assembly scanning when the host builds. (You *do* register `IRepository<CustomerEntity>`, but
that is handled by `AddPersistence()` / `AddCosmosDb(...)`, not per-entity code.)

---

## Host layer (`MyApp.Server`)

### `Program.cs`

```csharp
using Cirreum.Conductor;
using Cirreum.Runtime;
using Cirreum.Runtime.Extensions;        // MapApiEndpoints
using Microsoft.Extensions.Hosting;      // AddAuthentication
using Microsoft.AspNetCore.Hosting;      // AddPersistence
using MyApp.Domain;
using MyApp.Domain.Customers;

var builder = DomainApplication.CreateBuilder(args);

builder.AddAuthentication();     // Cirreum.Runtime.Authentication (configure schemes in the callback)
builder.AddPersistence();        // reads Cosmos settings from configuration

await using var app = builder.Build<CustomerDomainMarker>();

app.UseDefaultMiddleware();

app.MapApiEndpoints("/api/v1", api => {

    api.MapGet("/customers/{id}", static (
        string id,
        IDispatcher dispatcher,
        CancellationToken ct) =>
            dispatcher.DispatchAsync(new GetCustomer(id), ct));

    api.MapPost("/customers", static (
        CreateCustomer command,
        IDispatcher dispatcher,
        CancellationToken ct) =>
            dispatcher.DispatchAsync(command, ct));

    // PATCH: id from the route, new name from the body.
    api.MapPatch("/customers/{id}/name", static (
        string id,
        UpdateNameRequest body,
        IDispatcher dispatcher,
        CancellationToken ct) =>
            dispatcher.DispatchAsync(new UpdateCustomerName(id, body.Name, body.Etag), ct));
});

await app.RunAsync();

// Body DTO for the PATCH endpoint (the route supplies the id).
public sealed record UpdateNameRequest(string Name, string? Etag = null);
```

The endpoints return `Task<Result<T>>` directly — the API group's result filter maps them to
HTTP (`Customer` → 200, a `NotFoundException`-failed result → 404, a validation failure → 422, an
authorization failure → 403). Handlers never touch `HttpContext`.

---

## What happens at runtime, end to end

`GET /api/v1/customers/42`:

1. Minimal-API binds `id = "42"`, resolves `IDispatcher`, calls `DispatchAsync(new GetCustomer("42"))`.
2. Pipeline runs `GetCustomerValidator` (id non-empty ✓), then `GetCustomerAuthorizer`
   (caller has `app:user` ✓).
3. `GetCustomerHandler` runs; `FirstOrNullAsync` returns null → `Result<Customer>.Fail(new NotFoundException("42"))`.
4. Pipeline returns the failed `Result<Customer>`; the endpoint filter maps `NotFoundException` → **404**.

Had the handler thrown instead of returning `Fail`, the pipeline would have caught the exception
and produced the same failed `Result` — the dispatcher preserves a no-throw contract for all
non-fatal exceptions.

---

## Reusing this slice on other hosts

The domain and handlers are unchanged; only the host wiring differs.

```csharp
// Blazor WASM component
var result = await Dispatcher.DispatchAsync(new GetCustomer(id));
result.Switch(
    onSuccess: c => { Customer = c; StateHasChanged(); },
    onFailure: err => ErrorMessage = err.Message);

// Azure Function
var result = await _dispatcher.DispatchAsync(new GetCustomer(id));
return result.Match<IActionResult>(
    onSuccess: c => new OkObjectResult(c),
    onFailure: err => new NotFoundObjectResult(err.Message));
```
