using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using RelayFox.Api.Shared.Results;
using RelayFox.Api.Shared.Validation;

namespace RelayFox.Api.Modules.Webhooks.Features.CreateInbox;

internal static class CreateInboxEndpoint
{
    public static void MapCreateInbox(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapPost("/api/inboxes", async (
                [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] CreateInboxRequest? request,
                CreateInboxHandler handler,
                CancellationToken cancellationToken) =>
            {
                var result = await handler.HandleAsync(request, cancellationToken);
                return result.Match(inbox => TypedResults.Created($"/api/inboxes/{inbox.Token}", inbox));
            })
            .WithName("CreateInbox")
            .WithTags("Webhooks")
            .WithValidation<CreateInboxRequest>()
            .Produces<CreateInboxResponse>(StatusCodes.Status201Created);
}
