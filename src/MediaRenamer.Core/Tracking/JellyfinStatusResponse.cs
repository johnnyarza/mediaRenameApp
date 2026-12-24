namespace MediaRenamer.Core.Tracking;

/// <summary>GET /api/jellyfin: whether the tracker is signed in to Jellyfin and how the last watched-state sync went.</summary>
/// <param name="IsAdmin">Only an administrator can start Jellyfin library scans (after renames).</param>
public sealed record JellyfinStatusResponse(bool Connected, string? Address, string? UserName, bool IsAdmin, DateTimeOffset? LastSync, string? LastError);
