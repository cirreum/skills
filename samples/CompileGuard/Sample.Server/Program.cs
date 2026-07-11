using Cirreum.Conductor;
using Cirreum.Runtime;
using Cirreum.Runtime.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.AspNetCore.Hosting;
using Sample.Domain;
using Sample.Domain.Customers;

var builder = DomainApplication.CreateBuilder(args);

builder.AddAuthentication();
builder.AddPersistence();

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

    api.MapPatch("/customers/{id}/name", static (
        string id,
        UpdateNameRequest body,
        IDispatcher dispatcher,
        CancellationToken ct) =>
            dispatcher.DispatchAsync(new UpdateCustomerName(id, body.Name, body.Etag), ct));
});

await app.RunAsync();

public sealed record UpdateNameRequest(string Name, string? Etag = null);
