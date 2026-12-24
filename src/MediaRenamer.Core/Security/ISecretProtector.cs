namespace MediaRenamer.Core.Security;

/// <summary>
/// Encrypts secrets (the TMDB key) before they are written to settings.json.
/// The Windows app uses DPAPI, so only the same Windows user can read them back.
/// </summary>
public interface ISecretProtector
{
    /// <summary>Encrypts <paramref name="secret"/> into text that is safe to store.</summary>
    string Protect(string secret);

    /// <summary>Decrypts text made by <see cref="Protect"/>; null if it can't be read (another user or PC, or a damaged value).</summary>
    string? Unprotect(string protectedSecret);
}
