using MediaRenamer.Tracker.Data;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace MediaRenamer.Tracker.Jellyfin;

/// <summary>The saved Jellyfin sign-in, kept in the settings table. The token is encrypted with ASP.NET Core data protection.</summary>
public sealed class JellyfinConnection(TrackerDbContext db, IDataProtectionProvider protection)
{
    private const string AddressKey = "Jellyfin.Address";
    private const string UserIdKey = "Jellyfin.UserId";
    private const string UserNameKey = "Jellyfin.UserName";
    private const string TokenKey = "Jellyfin.Token";
    private const string IsAdminKey = "Jellyfin.IsAdmin";

    private readonly IDataProtector _protector = protection.CreateProtector("Jellyfin.Token");

    /// <summary>The session, or null when not connected (or the token can't be read any more).</summary>
    public async Task<JellyfinSession?> GetSessionAsync(CancellationToken cancellationToken)
    {
        var values = await ReadAsync(cancellationToken);
        if (values.GetValueOrDefault(AddressKey) is not { } address
            || values.GetValueOrDefault(UserIdKey) is not { } userId
            || values.GetValueOrDefault(TokenKey) is not { } token)
        {
            return null;
        }

        try
        {
            return new JellyfinSession(new Uri(address), userId, _protector.Unprotect(token));
        }
        catch (System.Security.Cryptography.CryptographicException)
        {
            return null;
        }
    }

    /// <summary>What is shown about the connection: address, user name and whether the user is an administrator.</summary>
    public async Task<(string? Address, string? UserName, bool IsAdmin)> GetInfoAsync(CancellationToken cancellationToken)
    {
        var values = await ReadAsync(cancellationToken);
        return (values.GetValueOrDefault(AddressKey), values.GetValueOrDefault(UserNameKey), values.GetValueOrDefault(IsAdminKey) == "true");
    }

    public async Task SaveAsync(JellyfinSession session, string userName, bool isAdmin, CancellationToken cancellationToken)
    {
        await ClearAsync(cancellationToken);
        db.Settings.AddRange(
            new TrackerSetting { Key = AddressKey, Value = session.Address.ToString() },
            new TrackerSetting { Key = UserIdKey, Value = session.UserId },
            new TrackerSetting { Key = UserNameKey, Value = userName },
            new TrackerSetting { Key = IsAdminKey, Value = isAdmin ? "true" : "false" },
            new TrackerSetting { Key = TokenKey, Value = _protector.Protect(session.Token) });
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task ClearAsync(CancellationToken cancellationToken)
    {
        await db.Settings.Where(s => s.Key.StartsWith("Jellyfin.")).ExecuteDeleteAsync(cancellationToken);

        // A new user (or a new server) has its own item ids and watched state: start over.
        await db.Episodes.Where(e => e.JellyfinId != null || e.WatchPending)
            .ExecuteUpdateAsync(s => s.SetProperty(e => e.JellyfinId, (string?)null).SetProperty(e => e.WatchPending, false), cancellationToken);
        await db.Movies.Where(m => m.JellyfinId != null || m.WatchPending)
            .ExecuteUpdateAsync(s => s.SetProperty(m => m.JellyfinId, (string?)null).SetProperty(m => m.WatchPending, false), cancellationToken);
    }

    private async Task<Dictionary<string, string>> ReadAsync(CancellationToken cancellationToken) =>
        await db.Settings.AsNoTracking().Where(s => s.Key.StartsWith("Jellyfin.")).ToDictionaryAsync(s => s.Key, s => s.Value ?? string.Empty, cancellationToken);
}
