using Cirreum.Persistence;

namespace Sample.Infrastructure.Messages;

// A container shared by several entity types is declared once, on a base record.
[Container("messages")]
[PartitionKeyPath("/recipientId")]
[DefaultTimeToLive(days: 730)]
public abstract record MessageEntity(string RecipientId) : Entity {
    protected override string GetPartitionKeyValue() => this.RecipientId;
}