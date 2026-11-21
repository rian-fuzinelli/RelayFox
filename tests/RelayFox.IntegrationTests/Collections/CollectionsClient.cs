using System.Net;
using System.Net.Http.Json;
using RelayFox.Api.Modules.Collections.Features;
using RelayFox.Api.Modules.Requests.Features.SavedRequests;

namespace RelayFox.IntegrationTests.Collections;

internal static class CollectionsClient
{
    public static async Task<CollectionResponse> CreateCollectionAsync(this HttpClient client, string token, string name)
    {
        var response = await client.PostAsJsonAsync($"/api/workspaces/{token}/collections", new CollectionBody(name), TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<CollectionResponse>(TestContext.Current.CancellationToken))!;
    }

    public static async Task<FolderResponse> CreateFolderAsync(this HttpClient client, string token, Guid collectionId, string name, Guid? parentId = null, int? position = null)
    {
        var response = await client.PostAsJsonAsync(
            $"/api/workspaces/{token}/collections/{collectionId}/folders", new FolderBody(name, parentId, position), TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<FolderResponse>(TestContext.Current.CancellationToken))!;
    }

    public static async Task<SavedRequestResponse> SaveRequestAsync(this HttpClient client, string token, string name, string url = "https://example.com/")
    {
        var response = await client.PostAsJsonAsync(
            $"/api/workspaces/{token}/requests",
            new SaveRequestBody(name, "GET", url, null, null, null, null, null, null, null),
            TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<SavedRequestResponse>(TestContext.Current.CancellationToken))!;
    }

    public static Task<HttpResponseMessage> PlaceAsync(this HttpClient client, string token, Guid requestId, Guid collectionId, Guid? folderId = null, int? position = null) =>
        client.PutAsJsonAsync(
            $"/api/workspaces/{token}/requests/{requestId}/placement",
            new PlacementBody(collectionId, folderId, position),
            TestContext.Current.CancellationToken);
}
