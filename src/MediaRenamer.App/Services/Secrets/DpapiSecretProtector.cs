using System.Security.Cryptography;
using System.Text;
using MediaRenamer.Core.Security;

namespace MediaRenamer.App.Services.Secrets;

/// <summary>
/// Encrypts secrets with Windows DPAPI for the current user: another Windows account, or a copy of
/// settings.json on another PC, can't read them.
/// </summary>
public sealed class DpapiSecretProtector : ISecretProtector
{
    /// <summary>Extra input so other apps using DPAPI for the same user can't decrypt our values by accident.</summary>
    private static readonly byte[] Entropy = "MediaRenamer.Secrets.v1"u8.ToArray();

    public string Protect(string secret)
    {
        var encrypted = ProtectedData.Protect(Encoding.UTF8.GetBytes(secret), Entropy, DataProtectionScope.CurrentUser);
        return Convert.ToBase64String(encrypted);
    }

    public string? Unprotect(string protectedSecret)
    {
        try
        {
            var decrypted = ProtectedData.Unprotect(Convert.FromBase64String(protectedSecret), Entropy, DataProtectionScope.CurrentUser);
            return Encoding.UTF8.GetString(decrypted);
        }
        catch (Exception ex) when (ex is CryptographicException or FormatException)
        {
            return null;
        }
    }
}
