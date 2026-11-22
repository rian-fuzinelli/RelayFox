namespace RelayFox.Api.Modules.Mocks.Contracts;

public sealed record MockCallReceived(
    Guid CallId,
    Guid MockServerId,
    Guid WorkspaceId,
    string Method,
    string Path,
    string Outcome,
    int Status,
    Guid? RuleId,
    DateTimeOffset ReceivedAt);
