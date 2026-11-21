using System.Diagnostics.CodeAnalysis;
using RelayFox.Api.Shared.Security;

namespace RelayFox.Api.Modules.Webhooks.Domain;

public sealed record InboxToken
{
    public const int Length = SecureToken.Length;

    private InboxToken(string value) => Value = value;

    public string Value { get; }

    public static InboxToken New() => new(SecureToken.New());

    public static bool TryParse(string? value, [NotNullWhen(true)] out InboxToken? token)
    {
        token = SecureToken.IsValid(value) ? new InboxToken(value!) : null;
        return token is not null;
    }

    public static InboxToken FromTrusted(string value) => new(value);

    public override string ToString() => Value;
}
