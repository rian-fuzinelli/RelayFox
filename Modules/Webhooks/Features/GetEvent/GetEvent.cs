using Microsoft.EntityFrameworkCore;
using RelayFox.Api.Modules.Webhooks.Domain;
using RelayFox.Api.Shared.Http;
using RelayFox.Api.Shared.Persistence;
using RelayFox.Api.Shared.Results;

namespace RelayFox.Api.Modules.Webhooks.Features.GetEvent;

public sealed record EventDetailResponse(
    Guid Id,
    DateTimeOffset ReceivedAt,
    string Method,
    string Path,
    string QueryString,
    Dictionary<string, string[]> Query,
    Dictionary<string, string[]> Headers,
    string? SourceIp,
    string? ContentType,
    long SizeBytes,
    BodyFormat BodyFormat,
    string? Body,
    string BodyBase64,
    EventMetadata Metadata);

public sealed class GetEventHandler(RelayFoxDbContext db)
{
    public async Task<Result<EventDetailResponse>> HandleAsync(string token, Guid eventId, CancellationToken cancellationToken)
    {
        var inbox = await db.FindByTokenAsync(token, cancellationToken);
        if (inbox.IsFailure)
        {
            return inbox.Error;
        }

        var captured = await db.Set<CapturedEvent>()
            .AsNoTracking()
            .SingleOrDefaultAsync(e => e.Id == eventId && e.InboxId == inbox.Value.Id, cancellationToken);

        return captured is null ? WebhookErrors.EventNotFound : ToResponse(captured);
    }

    private static EventDetailResponse ToResponse(CapturedEvent captured)
    {
        var format = BodyFormatDetector.Detect(captured.ContentType, captured.Body);
        return new EventDetailResponse(
            captured.Id,
            captured.ReceivedAt,
            captured.Method,
            captured.Path,
            captured.QueryString,
            captured.Query,
            captured.Headers,
            captured.SourceIp,
            captured.ContentType,
            captured.SizeBytes,
            format,
            BodyRenderer.Render(format, captured.Body),
            Convert.ToBase64String(captured.Body),
            captured.Metadata);
    }
}

internal static class GetEventEndpoint
{
    public static void MapGetEvent(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapGet("/api/inboxes/{token}/events/{eventId:guid}", async (
                string token,
                Guid eventId,
                GetEventHandler handler,
                CancellationToken cancellationToken) =>
                (await handler.HandleAsync(token, eventId, cancellationToken)).Match(detail => TypedResults.Ok(detail)))
            .WithName("GetEvent")
            .WithTags("Webhooks")
            .Produces<EventDetailResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound);
}
