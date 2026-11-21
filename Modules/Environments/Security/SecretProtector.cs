using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;

namespace RelayFox.Api.Modules.Environments.Security;

public sealed class SecretProtector(IDataProtectionProvider provider)
{
    public const string Purpose = "RelayFox.Environments.Secrets.v1";

    private readonly IDataProtector _protector = provider.CreateProtector(Purpose);

    public string Protect(string plain) => _protector.Protect(plain);

    public bool TryUnprotect(string cipher, [NotNullWhen(true)] out string? plain)
    {
        try
        {
            plain = _protector.Unprotect(cipher);
            return true;
        }
        catch (CryptographicException)
        {
            plain = null;
            return false;
        }
    }
}
