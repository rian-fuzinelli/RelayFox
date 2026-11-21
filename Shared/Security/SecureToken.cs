using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace RelayFox.Api.Shared.Security;

public static partial class SecureToken
{
    public const int Length = 43;
    private const int EntropyBytes = 32;

    public static string New() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(EntropyBytes));

    public static bool IsValid(string? value) => value is not null && TokenPattern().IsMatch(value);

    [GeneratedRegex("^[A-Za-z0-9_-]{43}$")]
    private static partial Regex TokenPattern();
}
