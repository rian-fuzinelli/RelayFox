using RelayFox.Api.Modules.Environments.Contracts;
using RelayFox.Api.Shared.Results;
using RelayFox.Api.Shared.Validation;

namespace RelayFox.Api.Modules.Collections.Features;

internal static class CollectionEndpoints
{
    public static void MapCollectionEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var collections = endpoints.MapGroup("/api/workspaces/{token}/collections").WithTags("Collections");

        collections.MapPost("/", async (string token, CollectionBody body, CollectionsHandler handler, CancellationToken ct) =>
                (await handler.CreateAsync(token, body, ct)).Match(c => TypedResults.Created($"/api/workspaces/{token}/collections/{c.Id}", c)))
            .WithName("CreateCollection").WithValidation<CollectionBody>()
            .Produces<CollectionResponse>(StatusCodes.Status201Created).ProducesProblem(StatusCodes.Status409Conflict);

        collections.MapGet("/", async (string token, CollectionsHandler handler, CancellationToken ct) =>
                (await handler.ListAsync(token, ct)).Match(list => TypedResults.Ok(list)))
            .WithName("ListCollections").Produces<CollectionList>();

        collections.MapGet("/{id:guid}", async (string token, Guid id, CollectionsHandler handler, CancellationToken ct) =>
                (await handler.GetAsync(token, id, ct)).Match(c => TypedResults.Ok(c)))
            .WithName("GetCollection").Produces<CollectionResponse>();

        collections.MapPut("/{id:guid}", async (string token, Guid id, CollectionBody body, CollectionsHandler handler, CancellationToken ct) =>
                (await handler.RenameAsync(token, id, body, ct)).Match(c => TypedResults.Ok(c)))
            .WithName("RenameCollection").WithValidation<CollectionBody>()
            .Produces<CollectionResponse>().ProducesProblem(StatusCodes.Status409Conflict);

        collections.MapGet("/{id:guid}/variables", async (string token, Guid id, CollectionsHandler handler, ICollectionVariables variables, CancellationToken ct) =>
            {
                var collection = await handler.FindAsync(token, id, ct);
                return collection.IsFailure
                    ? collection.Error.ToProblem()
                    : TypedResults.Ok(await variables.GetAsync(collection.Value.WorkspaceId, id, ct));
            })
            .WithName("GetCollectionVariables").Produces<VariablesResponse>();

        collections.MapPut("/{id:guid}/variables", async (string token, Guid id, ReplaceVariablesBody body, CollectionsHandler handler, ICollectionVariables variables, CancellationToken ct) =>
            {
                var collection = await handler.FindAsync(token, id, ct);
                return collection.IsFailure
                    ? collection.Error.ToProblem()
                    : (await variables.ReplaceAsync(collection.Value.WorkspaceId, id, body, ct)).Match(v => TypedResults.Ok(v));
            })
            .WithName("ReplaceCollectionVariables").WithValidation<ReplaceVariablesBody>().Produces<VariablesResponse>();

        var folders = collections.MapGroup("/{id:guid}/folders");

        folders.MapPost("/", async (string token, Guid id, FolderBody body, StructureHandler handler, CancellationToken ct) =>
                (await handler.CreateFolderAsync(token, id, body, ct)).Match(f => TypedResults.Created($"/api/workspaces/{token}/collections/{id}/folders/{f.Id}", f)))
            .WithName("CreateFolder").WithValidation<FolderBody>()
            .Produces<FolderResponse>(StatusCodes.Status201Created).ProducesProblem(StatusCodes.Status409Conflict);

        folders.MapPut("/{folderId:guid}", async (string token, Guid id, Guid folderId, RenameFolderBody body, StructureHandler handler, CancellationToken ct) =>
                (await handler.RenameFolderAsync(token, id, folderId, body, ct)).Match(f => TypedResults.Ok(f)))
            .WithName("RenameFolder").WithValidation<RenameFolderBody>()
            .Produces<FolderResponse>().ProducesProblem(StatusCodes.Status409Conflict);

        folders.MapPost("/{folderId:guid}/move", async (string token, Guid id, Guid folderId, MoveFolderBody body, StructureHandler handler, CancellationToken ct) =>
                (await handler.MoveFolderAsync(token, id, folderId, body, ct)).Match(f => TypedResults.Ok(f)))
            .WithName("MoveFolder")
            .Produces<FolderResponse>().ProducesProblem(StatusCodes.Status409Conflict);

        var placement = endpoints.MapGroup("/api/workspaces/{token}/requests/{requestId:guid}/placement").WithTags("Collections");

        placement.MapPut("/", async (string token, Guid requestId, PlacementBody body, StructureHandler handler, CancellationToken ct) =>
                (await handler.PlaceAsync(token, requestId, body, ct)).Match(p => TypedResults.Ok(p)))
            .WithName("PlaceSavedRequest").WithValidation<PlacementBody>()
            .Produces<PlacementResponse>();

        placement.MapDelete("/", async (string token, Guid requestId, StructureHandler handler, CancellationToken ct) =>
                (await handler.UnplaceAsync(token, requestId, ct)).Match(_ => TypedResults.NoContent()))
            .WithName("UnplaceSavedRequest")
            .Produces(StatusCodes.Status204NoContent);

        collections.ProducesProblem(StatusCodes.Status404NotFound);
        placement.ProducesProblem(StatusCodes.Status404NotFound);
    }
}
