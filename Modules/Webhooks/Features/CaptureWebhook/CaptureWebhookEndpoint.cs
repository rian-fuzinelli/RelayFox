using RelayFox.Api.Shared.Results;

namespace RelayFox.Api.Modules.Webhooks.Features.CaptureWebhook;

internal static class CaptureWebhookEndpoint
{
    private static readonly string[] AcceptedMethods =
        [HttpMethods.Get, HttpMethods.Post, HttpMethods.Put, HttpMethods.Delete, HttpMethods.Patch, HttpMethods.Head, HttpMethods.Options];

    public static void MapCaptureWebhook(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapMethods("/in/{token}/{**subPath}", AcceptedMethods, async (
                string token,
                string? subPath,
                HttpRequest request,
                CaptureWebhookHandler handler,
                CancellationToken cancellationToken) =>
            {
                var result = await handler.HandleAsync(token, subPath, request, cancellationToken);
                return result.Match(captured => TypedResults.Ok(captured));
            })
            .WithName("CaptureWebhook")
            .WithTags("Webhooks")
            .AllowAnonymous()
            .DisableAntiforgery()
            .Produces<CaptureWebhookResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status410Gone)
            .ProducesProblem(StatusCodes.Status413PayloadTooLarge);
}
