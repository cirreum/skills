---
name: cirreum-persistence
description: >
  How to use IRepository from Cirreum.Persistence.Azure in Cirreum CQRS applications.
  This is the go-to reference for persisting data in any Cirreum application using Azure Cosmos DB
  or NoSQL storage. Use this skill whenever the user mentions: CQRS with Cosmos DB or NoSQL,
  repository pattern in Cirreum, IRepository, writing command or query handlers that read/write
  data, defining entities for Cosmos DB, partition keys, patch/partial update operations,
  soft-delete, paging, or batch operations. Also trigger when someone asks how to store data in a
  Cirreum app, how to define a Cosmos DB entity, how to wire up persistence in handlers, or how to
  use Result or Result-of-T with database calls. Even if the user just says "I need to save
  something to the database" or "how do I do CQRS with CosmosDB" or "NoSQL repository" in a
  Cirreum context, this skill applies. Designed for both newcomers and experienced Cirreum developers.
---

# Cirreum Persistence — IRepository Usage Guide

**Targets Cirreum v1.0.** Assumes the domain model from the `cirreum` skill (operations,
`IOperationHandler`, `Result`).

This skill covers how to use the `IRepository<TEntity>` pattern provided by
`Cirreum.Persistence.Azure` inside Cirreum CQRS applications. It does **not** cover
installation or service registration — only the consumption side: defining entities,
injecting repositories, and calling them from Conductor handlers that return
`Result` or `Result<T>`.

---

## Entity Definitions

Every entity stored in Cosmos DB must inherit from one of two base records and be
decorated with container and partition key attributes.

### Base Types

| Base Record       | Use When                                         |
|-------------------|--------------------------------------------------|
| `Entity`          | Standard entity with auditing and etag support   |
| `SoftDeleteEntity`| Entity that supports soft-delete and restore     |

`Entity` implements `IEtagEntity` (optimistic concurrency via `Etag`),
`IAuditableEntity` (`CreatedBy`, `CreatedOn`, `ModifiedBy`, `ModifiedOn`), and
`ITimeToLiveEntity` (`TimeToLive`). The repository auto-populates audit fields on
create and update.

`SoftDeleteEntity` extends `Entity` with `IsDeleted`, `DeletedBy`, `DeletedOn`, and
`RestoreCount`. Queries automatically filter out soft-deleted items unless you pass
`includeDeleted: true`.

### Defining an Entity

```csharp
[Container("order")]
[PartitionKeyPath("/customerId")]
public record OrderEntity(
    string CustomerId,
    string ProductName,
    decimal Amount,
    OrderStatus Status
) : Entity {
    protected override string GetPartitionKeyValue() => this.CustomerId;
}
```

**Required elements:**

1. `[Container("name")]` — Cosmos container name. Normally one container per entity
   type; to put several types in one container see [Sharing a Container](#sharing-a-container).
2. `[PartitionKeyPath("/jsonPath")]` — JSON path to the partition key property.
   Defaults to `"/id"` if omitted.
3. Inherit from `Entity` or `SoftDeleteEntity`.
4. Override `GetPartitionKeyValue()` to return the partition key value — unless
   partitioning by `Id`, in which case the default implementation already returns
   `this.Id`.

Use C# `record` with a primary constructor. Properties are positional parameters.
Nullable parameters with defaults go last for optional fields.

### Partition Key Strategies

| Strategy      | Attribute                       | Override Returns     | Best For                       |
|---------------|---------------------------------|----------------------|--------------------------------|
| By ID         | `[PartitionKeyPath("/id")]`     | `this.Id`            | Point reads by ID              |
| By tenant     | `[PartitionKeyPath("/companyId")]` | `this.CompanyId`  | Multi-tenant queries           |
| By category   | `[PartitionKeyPath("/sessionId")]` | `this.SessionId`  | Scoped queries within category |
| Fixed/shared  | `[PartitionKeyPath("/partitionKey")]` | `"default"`    | Small, shared datasets         |

When the partition key differs from the entity ID, the repository encodes both into
the stored `id` field using a separator character. This is transparent — just use the
entity's `Id` property everywhere.

### Optional Attributes

**Unique keys** — enforce uniqueness within a logical partition:

```csharp
[Container("subscription")]
[PartitionKeyPath("/sessionId")]
public record SubscriptionEntity(
    string SessionId,
    [property: UniqueKey("uk_endpoint", "/endpointUrl")]
    string EndpointUrl,
    [property: UniqueKey("uk_endpoint", "/type")]
    SubscriptionType Type
) : Entity {
    protected override string GetPartitionKeyValue() => this.SessionId;
}
```

Properties sharing the same `KeyName` form a composite unique constraint.

**Indexing policy** — control Cosmos indexing at the entity level:

```csharp
[IndexingPolicy(IndexingMode.Consistent, Automatic = true)]
[ExcludedPath("/largeBlob/*")]
public record DocumentEntity(
    [property: IncludedPath] string Title,
    [property: CompositeIndex("byDate", 0, Order = CompositePathSortOrder.Descending)]
    DateTimeOffset CreatedDate,
    [property: SpatialIndex(SpatialType.Point)] Location Location
) : Entity;
```

Path auto-derivation checks `[JsonPropertyName]` first, then camelCases the C#
property name.

### Time to Live

Requires `Cirreum.Persistence.Azure` 4.1.0 or later (`Cirreum.Persistence.NoSql` 1.1.0).
Earlier versions never wrote `ttl` to the document.

Cosmos expiry has two parts: a **container** setting and an optional **per-item**
value. The per-item value is ignored unless time-to-live is on for the container.

**Per item** — `TimeToLive` on any `ITimeToLiveEntity` (`Entity` and
`SoftDeleteEntity` both are). It counts from the item's last write.

```csharp
entity.TimeToLive = TimeSpan.FromDays(30);      // expire 30 days after the last write
entity.TimeToLive = Timeout.InfiniteTimeSpan;   // never expire, even with a container default
entity.TimeToLive = null;                       // use the container default
```

Any other value under one second throws `ArgumentOutOfRangeException`.

**Per container** — decided by the entity type when the container is created:

| Entity declares                                    | Container time-to-live          |
|----------------------------------------------------|---------------------------------|
| `[DefaultTimeToLive(...)]` (any entity)            | On, with that default           |
| `ITimeToLiveEntity`, no attribute                  | On, no default (items opt in)   |
| Neither                                            | Off                             |

```csharp
[Container("audit")]
[PartitionKeyPath("/tenantId")]
[DefaultTimeToLive(days: 730)]
public record AuditEntity(string TenantId, string Action) : Entity {
    protected override string GetPartitionKeyValue() => this.TenantId;
}
```

`[DefaultTimeToLive]` takes `days`, `hours`, `minutes` and `seconds`, which are
summed; the total must be at least one second.

**The container setting is applied only when Cirreum creates the container** — that
is, with automatic resource creation enabled and the container not yet existing. An
existing container is never modified; a difference is logged on first use. To change
or remove a default on an existing container, update the container yourself (and
remove the attribute if removing the default). Setting a default on an existing
container is retroactive: items whose last write is older than the default are
deleted.

### Sharing a Container

When several entity types live in one container, declare the container **once on a
shared abstract base record**. Container attributes are inherited, so every derived
type resolves to the same settings.

```csharp
[Container("messages")]
[PartitionKeyPath("/recipientId")]
[DefaultTimeToLive(days: 730)]
public abstract record MessageEntity(string RecipientId) : Entity {
    protected override string GetPartitionKeyValue() => this.RecipientId;
}

public record SmsMessageEntity(string RecipientId, string PhoneNumber)
    : MessageEntity(RecipientId);

public record EmailMessageEntity(string RecipientId, string EmailAddress)
    : MessageEntity(RecipientId);
```

Do not repeat `[Container]` with the same name on unrelated types. With automatic
resource creation enabled, entity types that map to the same container must agree on
partition key path, unique keys, indexing policy and time-to-live; if they differ,
the first use of the second type throws `InvalidOperationException` naming both types
and the settings that differ. Property-level `[UniqueKey]` and index attributes count
too, so put those on the base record's properties, not on one derived type. Note
that an `Entity`-derived type and a type that is
not an `ITimeToLiveEntity` differ on time-to-live.

---

## Injecting the Repository

Repositories are injected via primary constructor into Conductor handlers:

```csharp
public sealed class GetOrderHandler(
    IRepository<OrderEntity> repository
) : IOperationHandler<GetOrder, Order> {
    // ...
}
```

You can inject multiple repositories when a handler touches several entity types:

```csharp
public sealed class CreateFromTemplateHandler(
    IRepository<ItemEntity> itemRepository,
    IRepository<TemplateEntity> templateRepository
) : IOperationHandler<CreateFromTemplate, string> {
    // ...
}
```

The available repository interfaces:

| Interface                    | Operations                        |
|------------------------------|-----------------------------------|
| `IRepository<TEntity>`      | Full CRUD + query + batch + paging|
| `IReadOnlyRepository<TEntity>` | Read, query, count, exists, paging |
| `IWriteOnlyRepository<TEntity>` | Create, update, delete, batch   |
| `IBatchRepository<TEntity>` | Batch create, update, delete      |

Prefer `IRepository<TEntity>` unless you need to restrict access intentionally.

---

## Handler Pattern

Every Conductor handler returns `Result` (void operations) or `Result<T>` (value-returning operations).

### Command returning void result

```csharp
public sealed class UpdateOrderHandler(
    IRepository<OrderEntity> repository
) : IOperationHandler<UpdateOrder> {

    public async Task<Result> HandleAsync(
        UpdateOrder operation,
        CancellationToken cancellationToken) {

        await repository.UpdatePartialAsync(
            operation.OrderId,
            patch => {
                if (operation.Status is not null) {
                    patch.Set(o => o.Status, operation.Status.Value);
                }
                if (operation.Amount is not null) {
                    patch.Set(o => o.Amount, operation.Amount.Value);
                }
            },
            operation.Etag,
            cancellationToken);

        return Result.Success;
    }
}
```

### Query returning a value

```csharp
public sealed class GetOrderHandler(
    IRepository<OrderEntity> repository
) : IOperationHandler<GetOrder, Order> {

    public async Task<Result<Order>> HandleAsync(
        GetOrder operation,
        CancellationToken cancellationToken) {

        var entity = await repository.GetAsync(operation.OrderId, cancellationToken);
        return entity.Map(); // implicit Result<Order> via implicit conversion
    }
}
```

### Returning failures

Use `Result.Fail(exception)` or `Result<T>.Fail(exception)` for business/validation
failures — never throw exceptions for expected error paths:

```csharp
var entity = await repository.FirstOrNullAsync(
    e => e.Id == operation.Id, includeDeleted: false, cancellationToken);

if (entity is null || !string.Equals(entity.OwnerId, operation.RequesterId, StringComparison.OrdinalIgnoreCase)) {
    return Result<Order>.Fail(new NotFoundException(operation.Id));
}

return Result<Order>.Success(entity.Map());
```

The `Result` type supports implicit conversion from `T` to `Result<T>` (success) and
from `Exception` to `Result<T>` (failure), so you can often just return the value
directly.

---

## Repository Operations Reference

### Create

```csharp
// Single item
await repository.CreateAsync(entity, cancellationToken);

// Multiple items
await repository.CreateAsync(entities, cancellationToken);
```

The repository auto-generates `Id`, sets audit fields (`CreatedBy`, `CreatedOn`), and
initializes soft-delete state. Do not set `Id` manually.

### Read

```csharp
// Point read by ID (most efficient — single partition, single document).
// NOTE: throws NotFoundException if the item does not exist.
var entity = await repository.GetAsync(id, cancellationToken);

// Nullable lookup — returns null instead of throwing when nothing matches
var maybe = await repository.FirstOrNullAsync(e => e.Id == id, includeDeleted: false, cancellationToken);

// Multiple IDs
var entities = await repository.GetManyAsync(ids, cancellationToken);

// All items in container
var all = await repository.GetAllAsync(cancellationToken);

// Include soft-deleted items
var entity = await repository.GetAsync(id, includeDeleted: true, cancellationToken);
```

### Update

```csharp
// Full replace (uses etag for concurrency by default)
await repository.UpdateAsync(entity, cancellationToken);

// Full replace ignoring etag
await repository.UpdateAsync(entity, ignoreEtag: true, cancellationToken);

// Partial update (patch) — preferred for updating specific fields
await repository.UpdatePartialAsync(
    id,
    patch => {
        patch.Set(e => e.Name, "new name");
        patch.Increment(e => e.ViewCount, 1);
        patch.Remove(e => e.ObsoleteField);
    },
    etag,          // pass null to skip concurrency check
    cancellationToken);
```

**Patch operations** (max 10 per call):
- `Set(expr, value)` — set a property
- `Replace(expr, value)` — replace a property (must exist)
- `Add(expr, value)` — add a property (or to array)
- `Remove(expr)` — remove a property
- `Increment(expr, value)` — increment numeric property (long or double)

All patch methods also have `*ByPath(string path, ...)` variants for dynamic paths.

### Delete

```csharp
// Soft delete (default) — marks IsDeleted = true, sets DeletedBy/DeletedOn
await repository.DeleteAsync(id, cancellationToken);
await repository.DeleteAsync(entity, cancellationToken);

// Hard delete — permanently removes
await repository.DeleteAsync(id, cancellationToken, softDelete: false);
await repository.DeleteAsync(entity, cancellationToken, softDelete: false);
```

### Restore (soft-deleted items)

```csharp
var (restored, entity) = await repository.RestoreAsync(id, cancellationToken);
```

### Query

```csharp
// LINQ predicate
var results = await repository.QueryAsync(
    e => e.Status == OrderStatus.Active,
    includeDeleted: false,
    cancellationToken);

// First or null
var item = await repository.FirstOrNullAsync(
    e => e.Email == operation.Email,
    includeDeleted: false,
    cancellationToken);

// Raw Cosmos SQL (parameterized)
var results = await repository.QueryAsync(
    "SELECT * FROM c WHERE c.startDate <= @now AND c.isActive = true",
    [new KeyValuePair<string, string>("@now", DateTimeOffset.UtcNow.ToString("o"))],
    cancellationToken);

// Raw Cosmos SQL (plain string)
var results = await repository.QueryAsync(
    "SELECT * FROM c WHERE c.type = 'premium'",
    cancellationToken);

// Streaming (IAsyncEnumerable)
await foreach (var item in repository.SequenceQueryAsync(
    e => e.IsActive, includeDeleted: false, maxResults: 100, cancellationToken)) {
    // process each item as it arrives
}
```

The `QueryAsync(predicate)` overload takes an optional `bool includeDeleted`
parameter (defaults to `false`). The SQL overloads do not filter soft-deleted items
automatically — you must handle that in your query.

### Count & Exists

```csharp
var count = await repository.CountAsync(cancellationToken);
var count = await repository.CountAsync(e => e.IsActive, cancellationToken: cancellationToken);

var exists = await repository.ExistsAsync(id, cancellationToken: cancellationToken);
var exists = await repository.ExistsAsync(e => e.Email == email, includeDeleted: false, cancellationToken);
```

### Paging

Three paging strategies are available:

```csharp
// Cursor-based (continuation token — best for "load more" UIs)
var page = await repository.PageCursorAsync(
    predicate: e => e.IsActive,
    includeDeleted: false,
    pageSize: 25,
    cursor: operation.Cursor,    // null for first page
    cancellationToken);
// Returns CursorResult<T> { Items, NextCursor, HasNextPage }

// Offset-based (page number — for traditional pagination)
var page = await repository.PageAsync(
    predicate: null,           // null = no filter
    includeDeleted: false,
    pageNumber: operation.Page,
    pageSize: 25,
    cancellationToken);
// Returns PagedResult<T> { Items, TotalCount, PageSize, PageNumber, TotalPages, HasNextPage }

// Slice (just "give me N items")
var slice = await repository.SliceAsync(
    predicate: e => e.Priority > 5,
    includeDeleted: false,
    count: 10,
    cancellationToken);
// Returns SliceResult<T> { Items, Count, IsEmpty }
```

All paging result types have a `.Map(selector)` method for projecting entities to
DTOs.

### Batch Operations

Batch operations process multiple items in a single Cosmos transactional batch.
All items in a batch **must share the same partition key**.

```csharp
await repository.CreateAsBatchAsync(items, cancellationToken);
await repository.UpdateAsBatchAsync(items, cancellationToken);
await repository.DeleteAsBatchAsync(items, cancellationToken);
await repository.DeleteAsBatchAsync(items, cancellationToken, softDelete: false);
var restoreResults = await repository.RestoreAsBatchAsync(items, cancellationToken);
```

---

## Result Type Quick Reference

Handlers return `Result` or `Result<T>` from `Cirreum.Result`.

### Creating results

```csharp
Result.Success                              // void success (a property)
Result.Fail(new BadRequestException("msg")) // void failure
Result<T>.Success(value)                    // typed success (a method)
Result<T>.Fail(new NotFoundException(id))   // typed failure — pass keys, not a message
return value;                               // implicit Result<T>.Success(value)
```

### Chaining results

```csharp
// Map: transform value on success
result.Map(entity => entity.ToDto());

// Then: chain another Result-returning operation
result.Then(entity => ValidateAndTransform(entity));

// Ensure: validate with predicate
result.Ensure(
    x => x.Amount > 0,
    x => new BadRequestException("Amount must be positive"));

// OnSuccess / OnFailure: side effects
result
    .OnSuccess(x => logger.LogInformation("Created {Id}", x.Id))
    .OnFailure(ex => logger.LogError(ex, "Creation failed"));

// Match: fold to a single value
var message = result.Match(
    onSuccess: x => $"Created {x.Id}",
    onFailure: ex => $"Error: {ex.Message}");
```

### Async extensions

All chaining methods have async variants (`MapAsync`, `ThenAsync`, `EnsureAsync`,
etc.) that work with `Task<Result<T>>` and `ValueTask<Result<T>>`.

---

## Common Patterns

### Read-validate-act

The most common handler pattern: read an entity, verify the caller has access, then
perform the operation.

```csharp
public async Task<Result> HandleAsync(
    DeleteItem operation, CancellationToken cancellationToken) {

    var entity = await repository.FirstOrNullAsync(
        e => e.Id == operation.ItemId, includeDeleted: false, cancellationToken);

    if (entity is null || !string.Equals(entity.OwnerId, operation.CompanyId, StringComparison.OrdinalIgnoreCase)) {
        return Result.Fail(new NotFoundException(operation.ItemId));
    }

    await repository.DeleteAsync(entity, cancellationToken, softDelete: false);
    return Result.Success;
}
```

### Conditional partial update

Use `UpdatePartialAsync` when the request only changes some fields. This is more
efficient than a full replace because it only writes the changed properties.

```csharp
await repository.UpdatePartialAsync(
    operation.Id,
    patch => {
        if (operation.Name is not null) {
            patch.Set(e => e.Name, operation.Name);
        }
        if (operation.Description is not null) {
            patch.Set(e => e.Description, operation.Description);
        }
    },
    operation.Etag,
    cancellationToken);
```

### Query with entity-to-DTO mapping

```csharp
public async Task<Result<IReadOnlyList<ItemDto>>> HandleAsync(
    GetActiveItems operation, CancellationToken cancellationToken) {

    var entities = await repository.QueryAsync(
        e => e.IsActive,
        includeDeleted: false,
        cancellationToken);

    return entities.MapResults(); // extension method: maps list + wraps in Result
}
```

### Cross-repository operations

```csharp
var template = await templateRepository.GetAsync(operation.TemplateId, cancellationToken);

var entity = new ItemEntity(template.Name, template.DefaultValues);
await itemRepository.CreateAsync(entity, cancellationToken);

// Update template usage tracking
await templateRepository.UpdatePartialAsync(
    template.Id,
    patch => patch.Set(t => t.LastUsedAt, DateTimeOffset.UtcNow),
    template.Etag,
    cancellationToken);

return entity.Id;
```

---

## Testing with InMemoryRepository

`InMemoryRepository<TEntity>` implements the same interface and is automatically
registered when using the in-memory persistence provider. It mirrors all operations
including soft-delete, auditing, and etag concurrency — but stores data in memory.

The one limitation: raw SQL string queries (`QueryAsync(string, ...)`) throw
`NotImplementedException`. Use LINQ predicates in code that needs to be testable
with the in-memory provider.
