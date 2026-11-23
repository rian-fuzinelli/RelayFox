using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using RelayFox.Api.Modules.Webhooks.Features.CreateInbox;
using RelayFox.Api.Modules.Webhooks.Options;
using RelayFox.Api.Modules.Webhooks.Domain;
using RelayFox.Api.Shared.Persistence;
using RelayFox.Api.Shared.Results;

namespace RelayFox.Api.Modules.Webhooks.Features.GetInbox;

public sealed record GetInboxResponse(string Token, string Url, DateTimeOffset CreatedAt, DateTimeOffset ExpiresAt, bool IsExpired, int EventCount);

public sealed class GetInboxHandler(RelayFoxDbContext db, TimeProvider timeProvider, IOptions<WebhookInboxOptions> options)
{
    public async Task<Result<GetInboxResponse>> HandleAsync(string token, CancellationToken cancellationToken)
    {
        var inbox = await db.FindByTokenAsync(token, cancellationToken);
        if (inbox.IsFailure)
        {
            return inbox.Error;
        }

        var eventCount = await db.Set<CapturedEvent>().CountAsync(e => e.InboxId == inbox.Value.Id, cancellationToken);
        return new GetInboxResponse(inbox.Value.Token.Value, InboxUrl.For(options.Value, inbox.Value.Token), inbox.Value.CreatedAt, inbox.Value.ExpiresAt, inbox.Value.IsExpired(timeProvider), eventCount);
    }
}

internal static class GetInboxEndpoint
{
    public static void MapGetInbox(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapGet("/api/inboxes/{token}", async (string token, GetInboxHandler handler, CancellationToken cancellationToken) =>
                (await handler.HandleAsync(token, cancellationToken)).Match(inbox => TypedResults.Ok(inbox)))
            .WithName("GetInbox")
            .WithTags("Webhooks")
            .Produces<GetInboxResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound);
}
