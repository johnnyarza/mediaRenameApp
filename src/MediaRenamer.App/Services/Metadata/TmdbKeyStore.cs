using MediaRenamer.Core.Security;
using MediaRenamer.Core.Settings;
using MediaRenamer.Providers.Tmdb;

namespace MediaRenamer.App.Services.Metadata;

/// <summary>
/// The user's TMDB key: kept encrypted in settings.json, decrypted when the TMDB client needs it.
/// </summary>
public sealed class TmdbKeyStore(SettingsService settings, ISecretProtector protector) : ITmdbCredentials
{
    private readonly Lock _lock = new();
    private string? _decryptedFrom;
    private string? _key;

    /// <summary>The key, or null when none is saved (or it was saved by another Windows user).</summary>
    public string? Key
    {
        get
        {
            var stored = settings.Current.TmdbKeyProtected;
            if (stored is null)
            {
                return null;
            }

            lock (_lock)
            {
                if (stored != _decryptedFrom)
                {
                    _key = protector.Unprotect(stored);
                    _decryptedFrom = stored;
                }

                return _key;
            }
        }
    }

    /// <summary>Saves <paramref name="key"/> encrypted; null or blank removes the saved key.</summary>
    public void Save(string? key)
    {
        var stored = string.IsNullOrWhiteSpace(key) ? null : protector.Protect(key.Trim());
        settings.Update(s => s with { TmdbKeyProtected = stored });
    }
}
