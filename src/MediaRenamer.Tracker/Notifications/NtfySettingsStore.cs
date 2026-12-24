using MediaRenamer.Tracker.Data;
using Microsoft.EntityFrameworkCore;

namespace MediaRenamer.Tracker.Notifications;

/// <summary>Reads and saves <see cref="NtfySettings"/> in the Settings table.</summary>
public sealed class NtfySettingsStore(TrackerDbContext db)
{
    private const string EnabledKey = "NtfyEnabled";
    private const string ServerKey = "NtfyServer";
    private const string TopicKey = "NtfyTopic";
    private const string PageKey = "PageAddress";

    public async Task<NtfySettings> LoadAsync(CancellationToken cancellationToken)
    {
        var saved = await db.Settings.AsNoTracking()
            .Where(s => s.Key == EnabledKey || s.Key == ServerKey || s.Key == TopicKey || s.Key == PageKey)
            .ToDictionaryAsync(s => s.Key, s => s.Value, cancellationToken);
        return new NtfySettings(saved.GetValueOrDefault(EnabledKey) == "true", saved.GetValueOrDefault(ServerKey),
            saved.GetValueOrDefault(TopicKey), saved.GetValueOrDefault(PageKey));
    }

    public async Task SaveAsync(NtfySettings settings, CancellationToken cancellationToken)
    {
        await SetAsync(EnabledKey, settings.Enabled ? "true" : "false", cancellationToken);
        await SetAsync(ServerKey, settings.Server?.Trim(), cancellationToken);
        await SetAsync(TopicKey, settings.Topic?.Trim(), cancellationToken);
        await SetAsync(PageKey, settings.PageAddress, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task SetAsync(string key, string? value, CancellationToken cancellationToken)
    {
        if (await db.Settings.FindAsync([key], cancellationToken) is { } setting)
        {
            setting.Value = value;
        }
        else
        {
            db.Settings.Add(new TrackerSetting { Key = key, Value = value });
        }
    }
}
