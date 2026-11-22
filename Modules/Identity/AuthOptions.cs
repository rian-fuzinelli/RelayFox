using System.ComponentModel.DataAnnotations;
using System.Text;

namespace RelayFox.Api.Modules.Identity;

public sealed class AuthOptions
{
    public const string SectionName = "Auth";
    public const int MinSigningKeyBytes = 32;

    /// <summary>HMAC-SHA256 key, at least 32 bytes. Development generates an ephemeral one when unset.</summary>
    public string SigningKey { get; set; } = string.Empty;

    public string Issuer { get; set; } = "relayfox";

    public string Audience { get; set; } = "relayfox";

    [Range(1, int.MaxValue)]
    public int AccessTokenMinutes { get; set; } = 15;

    [Range(1, 3650)]
    public int RefreshTokenDays { get; set; } = 30;

    public byte[] KeyBytes => Encoding.UTF8.GetBytes(SigningKey);
}
