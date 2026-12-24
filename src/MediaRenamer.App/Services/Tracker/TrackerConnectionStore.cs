using MediaRenamer.Core.Security;
using MediaRenamer.Core.Settings;

namespace MediaRenamer.App.Services.Tracker;

/// <summary>The tracker server's address and access key. The key is kept encrypted in settings.json.</summary>
public sealed class TrackerConnectionStore(SettingsService settings, ISecretProtector protector)
{
    public string? Address => settings.Current.Tracker.Address;

    /// <summary>The key, or null when none is saved (or it was saved by another Windows user).</summary>
    public string? AccessKey => settings.Current.Tracker.AccessKeyProtected is { } stored ? protector.Unprotect(stored) : null;

    /// <summary>Saves both; a null address forgets the server.</summary>
    public void Save(string? address, string? accessKey)
    {
        var protectedKey = address is null || string.IsNullOrWhiteSpace(accessKey) ? null : protector.Protect(accessKey.Trim());
        settings.Update(s => s with { Tracker = s.Tracker with { Address = address, AccessKeyProtected = protectedKey } });
    }

    /// <summary>Whether the app says that no tracker is set up ("Don't remind me" turns it off).</summary>
    public bool RemindWhenNotSetUp
    {
        get => settings.Current.Tracker.RemindWhenNotSetUp;
        set => settings.Update(s => s with { Tracker = s.Tracker with { RemindWhenNotSetUp = value } });
    }
}
