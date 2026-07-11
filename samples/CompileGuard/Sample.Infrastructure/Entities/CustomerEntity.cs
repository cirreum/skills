using System.Text.Json.Serialization;
using Cirreum.Persistence;

namespace Sample.Infrastructure.Customers;

[Container("customers")]
[PartitionKeyPath("/tenantId")]
public record CustomerEntity : SoftDeleteEntity {
    [JsonPropertyName("tenantId")]
    public string TenantId { get; init; } = "";
    public string Name { get; set; } = "";

    protected override string GetPartitionKeyValue() => this.TenantId;
}
