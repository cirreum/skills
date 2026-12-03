namespace Sample.Infrastructure.Messages;

public record EmailMessageEntity(string RecipientId, string EmailAddress)
    : MessageEntity(RecipientId) {

    public static EmailMessageEntity ShortLived(string recipientId, string emailAddress) =>
        new(recipientId, emailAddress) { TimeToLive = TimeSpan.FromDays(30) };
}