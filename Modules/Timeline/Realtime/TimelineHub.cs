using Microsoft.AspNetCore.SignalR;
using RelayFox.Api.Modules.Identity.Contracts;
using RelayFox.Api.Modules.Timeline.Features;
using RelayFox.Api.Modules.Workspaces.Contracts;

namespace RelayFox.Api.Modules.Timeline.Realtime;

public sealed class TimelineHub(IWorkspaceAccess workspaces) : Hub
{
    public const string Route = "/hubs/timeline";
    public const string EntryAddedMethod = "EntryAdded";

    public static string GroupFor(Guid workspaceId) => $"timeline:{workspaceId}";

    public async Task Subscribe(string workspaceToken)
    {
        var workspace = await workspaces.ResolveAsync(workspaceToken, CallerOf(Context), Context.ConnectionAborted);
        if (workspace.IsFailure)
        {
            throw new HubException("workspace_not_found");
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, GroupFor(workspace.Value.Id), Context.ConnectionAborted);
    }

    private static Caller CallerOf(HubCallerContext context) => Caller.From(context.User, context.GetHttpContext());

    public async Task Unsubscribe(string workspaceToken)
    {
        var workspace = await workspaces.ResolveAsync(workspaceToken, CallerOf(Context), Context.ConnectionAborted);
        if (workspace.IsSuccess)
        {
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, GroupFor(workspace.Value.Id), Context.ConnectionAborted);
        }
    }
}

public interface ITimelineNotifier
{
    Task EntryAddedAsync(Guid workspaceId, TimelineEntryDto entry, CancellationToken cancellationToken);
}

public sealed class SignalRTimelineNotifier(IHubContext<TimelineHub> hubContext) : ITimelineNotifier
{
    public Task EntryAddedAsync(Guid workspaceId, TimelineEntryDto entry, CancellationToken cancellationToken) =>
        hubContext.Clients.Group(TimelineHub.GroupFor(workspaceId)).SendAsync(TimelineHub.EntryAddedMethod, entry, cancellationToken);
}
