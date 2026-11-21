using RelayFox.Api.Shared.Results;

namespace RelayFox.Api.Modules.Webhooks.Domain;

public static class WebhookErrors
{
    public static readonly Error InboxNotFound =
        Error.NotFound("webhooks.inbox_not_found", "No inbox exists for the given token.");

    public static readonly Error InboxExpired =
        Error.Gone("webhooks.inbox_expired", "The inbox has expired and no longer accepts requests.");

    public static readonly Error EventNotFound =
        Error.NotFound("webhooks.event_not_found", "The event does not exist in this inbox.");

    public static Error PayloadTooLarge(long maxBytes) =>
        Error.PayloadTooLarge("webhooks.payload_too_large", $"The request body exceeds the limit of {maxBytes} bytes.");
}
