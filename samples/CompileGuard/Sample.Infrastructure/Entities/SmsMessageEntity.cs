namespace Sample.Infrastructure.Messages;

public record SmsMessageEntity(string RecipientId, string PhoneNumber)
    : MessageEntity(RecipientId) {

    public static SmsMessageEntity Pinned(string recipientId, string phoneNumber) =>
        new(recipientId, phoneNumber) { TimeToLive = Timeout.InfiniteTimeSpan };
}