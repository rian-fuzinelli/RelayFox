using System.Diagnostics.CodeAnalysis;
using RelayFox.Api.Shared.Security;

namespace RelayFox.Api.Modules.Workspaces.Domain;

public sealed record WorkspaceToken
{
    private WorkspaceToken(string value) => Value = value;

    public string Value { get; }

    public static WorkspaceToken New() => new(SecureToken.New());

    public static bool TryParse(string? value, [NotNullWhen(true)] out WorkspaceToken? token)
    {
        token = SecureToken.IsValid(value) ? new WorkspaceToken(value!) : null;
        return token is not null;
    }

    public static WorkspaceToken FromTrusted(string value) => new(value);

    public override string ToString() => Value;
}
