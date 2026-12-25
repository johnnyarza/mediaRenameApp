namespace MediaRenamer.Core.Tracking;

/// <summary>GET /api/jellyfin: whether the tracker is signed in to Jellyfin and how the last watched-state sync went.</summary>
/// <param name="IsAdmin">Only an administrator can start Jellyfin library scans (after renames).</param>
/// <param name="Version">Jellyfin's version ("12.4.0"), from its public info; null when unknown (or an older tracker).</param>
public sealed record JellyfinStatusResponse(
    bool Connected, string? Address, string? UserName, bool IsAdmin, DateTimeOffset? LastSync, string? LastError, string? Version = null);
