using System.Net;
using System.Net.Http.Json;
using RelayFox.Api.Modules.Workspaces.Features;
using RelayFox.IntegrationTests.Infrastructure;

namespace RelayFox.IntegrationTests.Identity;

public sealed class MembershipTests(RelayFoxApiFactory factory, TargetServer target)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<(HttpClient Client, Guid UserId, string Email)> NewUserAsync()
    {
        var email = $"user-{Guid.NewGuid():N}@relayfox.test";
        var session = await factory.RegisterAsync(email);
        return (factory.CreateClientFor(session.AccessToken), session.User.Id, email);
    }

    [Fact]
    public async Task Creator_is_owner_and_others_cannot_see_the_workspace()
    {
        var (owner, _, _) = await NewUserAsync();
        var (stranger, _, _) = await NewUserAsync();
        var workspace = await owner.CreateWorkspaceAsync();

        var mine = await owner.GetFromJsonAsync<MyWorkspaceList>("/api/workspaces", TestJson.Options, Ct);
        var theirs = await stranger.GetFromJsonAsync<MyWorkspaceList>("/api/workspaces", TestJson.Options, Ct);
        var strangerGet = await stranger.GetAsync($"/api/workspaces/{workspace.Token}", Ct);
        var strangerExecute = await stranger.PostAsJsonAsync($"/api/workspaces/{workspace.Token}/executions", ApiClientExtensions.Get(target.Url("/status/200")), Ct);

        Assert.Equal(("owner", workspace.Token), (mine!.Items.Single().Role, mine.Items.Single().Token));
        Assert.Empty(theirs!.Items);
        Assert.Equal(HttpStatusCode.NotFound, strangerGet.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, strangerExecute.StatusCode);
    }

    [Fact]
    public async Task Owner_invites_member_who_can_use_but_not_administer()
    {
        var (owner, ownerId, _) = await NewUserAsync();
        var (member, memberId, memberEmail) = await NewUserAsync();
        var (third, thirdId, thirdEmail) = await NewUserAsync();
        var workspace = await owner.CreateWorkspaceAsync();

        var invite = await owner.PostAsJsonAsync($"/api/workspaces/{workspace.Token}/members", new InviteBody(memberEmail.ToUpperInvariant()), Ct);
        var again = await owner.PostAsJsonAsync($"/api/workspaces/{workspace.Token}/members", new InviteBody(memberEmail), Ct);
        var unknown = await owner.PostAsJsonAsync($"/api/workspaces/{workspace.Token}/members", new InviteBody("nobody@relayfox.test"), Ct);
        var members = await member.GetFromJsonAsync<MemberList>($"/api/workspaces/{workspace.Token}/members", TestJson.Options, Ct);
        var memberWorks = await member.ExecuteAsync(workspace.Token, ApiClientExtensions.Get(target.Url("/status/200")));
        var memberInvites = await member.PostAsJsonAsync($"/api/workspaces/{workspace.Token}/members", new InviteBody(thirdEmail), Ct);
        var memberRemovesOwner = await member.DeleteAsync($"/api/workspaces/{workspace.Token}/members/{ownerId}", Ct);
        var memberDeletes = await member.DeleteAsync($"/api/workspaces/{workspace.Token}", Ct);
        var memberKeys = await member.GetAsync($"/api/workspaces/{workspace.Token}/api-keys", Ct);
        var ownerLeaves = await owner.DeleteAsync($"/api/workspaces/{workspace.Token}/members/{ownerId}", Ct);

        Assert.Equal(HttpStatusCode.Created, invite.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Equal([(ownerId, "owner"), (memberId, "member")], members!.Items.Select(m => (m.UserId, m.Role)));
        Assert.Equal(memberEmail, members.Items[1].Email);
        Assert.Equal("success", memberWorks.Outcome);
        Assert.Equal(HttpStatusCode.Forbidden, memberInvites.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, memberRemovesOwner.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, memberDeletes.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, memberKeys.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, ownerLeaves.StatusCode);
        Assert.NotEqual(Guid.Empty, thirdId);
        third.Dispose();
    }

    [Fact]
    public async Task Member_can_leave_and_owner_can_remove()
    {
        var (owner, _, _) = await NewUserAsync();
        var (leaver, leaverId, leaverEmail) = await NewUserAsync();
        var (removed, removedId, removedEmail) = await NewUserAsync();
        var workspace = await owner.CreateWorkspaceAsync();
        await owner.PostAsJsonAsync($"/api/workspaces/{workspace.Token}/members", new InviteBody(leaverEmail), Ct);
        await owner.PostAsJsonAsync($"/api/workspaces/{workspace.Token}/members", new InviteBody(removedEmail), Ct);

        var leave = await leaver.DeleteAsync($"/api/workspaces/{workspace.Token}/members/{leaverId}", Ct);
        var remove = await owner.DeleteAsync($"/api/workspaces/{workspace.Token}/members/{removedId}", Ct);

        Assert.Equal(HttpStatusCode.NoContent, leave.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, remove.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await leaver.GetAsync($"/api/workspaces/{workspace.Token}", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await removed.GetAsync($"/api/workspaces/{workspace.Token}", Ct)).StatusCode);
    }

    [Fact]
    public async Task Owner_deletes_the_workspace()
    {
        var (owner, _, _) = await NewUserAsync();
        var workspace = await owner.CreateWorkspaceAsync();

        var delete = await owner.DeleteAsync($"/api/workspaces/{workspace.Token}", Ct);

        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync($"/api/workspaces/{workspace.Token}", Ct)).StatusCode);
        Assert.Empty((await owner.GetFromJsonAsync<MyWorkspaceList>("/api/workspaces", TestJson.Options, Ct))!.Items);
    }

    [Fact]
    public async Task Api_key_gives_member_access_until_revoked()
    {
        var (owner, _, _) = await NewUserAsync();
        var workspace = await owner.CreateWorkspaceAsync();
        var other = await owner.CreateWorkspaceAsync();
        var created = (await (await owner.PostAsJsonAsync($"/api/workspaces/{workspace.Token}/api-keys", new ApiKeyBody("ci"), Ct))
            .Content.ReadFromJsonAsync<CreatedApiKeyResponse>(TestJson.Options, Ct))!;
        using var keyClient = factory.CreateAnonymousClient();
        keyClient.DefaultRequestHeaders.Add("X-Api-Key", created.Key);

        var works = await keyClient.ExecuteAsync(workspace.Token, ApiClientExtensions.Get(target.Url("/status/200")));
        var otherWorkspace = await keyClient.GetAsync($"/api/workspaces/{other.Token}", Ct);
        var ownerAction = await keyClient.DeleteAsync($"/api/workspaces/{workspace.Token}", Ct);
        var listed = await owner.GetFromJsonAsync<ApiKeyList>($"/api/workspaces/{workspace.Token}/api-keys", TestJson.Options, Ct);
        var revoke = await owner.DeleteAsync($"/api/workspaces/{workspace.Token}/api-keys/{created.Id}", Ct);
        var afterRevoke = await keyClient.GetAsync($"/api/workspaces/{workspace.Token}", Ct);
        using var garbage = factory.CreateAnonymousClient();
        garbage.DefaultRequestHeaders.Add("X-Api-Key", "rfx_not-a-real-key");

        Assert.Equal("success", works.Outcome);
        Assert.Equal(HttpStatusCode.NotFound, otherWorkspace.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, ownerAction.StatusCode);
        var listedKey = Assert.Single(listed!.Items);
        Assert.Equal((created.Prefix, "ci"), (listedKey.Prefix, listedKey.Name));
        Assert.NotNull(listedKey.LastUsedAt);
        Assert.DoesNotContain(created.Key, await (await owner.GetAsync($"/api/workspaces/{workspace.Token}/api-keys", Ct)).Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.NoContent, revoke.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, afterRevoke.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await garbage.GetAsync($"/api/workspaces/{workspace.Token}", Ct)).StatusCode);
    }

    [Fact]
    public async Task At_most_ten_active_api_keys()
    {
        var (owner, _, _) = await NewUserAsync();
        var workspace = await owner.CreateWorkspaceAsync();
        for (var index = 0; index < 10; index++)
        {
            (await owner.PostAsJsonAsync($"/api/workspaces/{workspace.Token}/api-keys", new ApiKeyBody($"k{index}"), Ct)).EnsureSuccessStatusCode();
        }

        var extra = await owner.PostAsJsonAsync($"/api/workspaces/{workspace.Token}/api-keys", new ApiKeyBody("extra"), Ct);

        Assert.Equal(HttpStatusCode.BadRequest, extra.StatusCode);
    }

    [Fact]
    public async Task Public_urls_still_work_without_login()
    {
        using var anonymous = factory.CreateAnonymousClient();
        var inbox = await anonymous.CreateInboxAsync();

        var capture = await anonymous.PostAsync($"/in/{inbox.Token}/hook", new StringContent("{}"), Ct);
        var events = await anonymous.GetAsync($"/api/inboxes/{inbox.Token}/events", Ct);
        var mock = await anonymous.GetAsync("/mock/AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA/x", Ct);

        Assert.Equal(HttpStatusCode.OK, capture.StatusCode);
        Assert.Equal(HttpStatusCode.OK, events.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, mock.StatusCode);
    }
}
