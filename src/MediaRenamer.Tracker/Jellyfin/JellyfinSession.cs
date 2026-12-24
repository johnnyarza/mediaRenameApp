namespace MediaRenamer.Tracker.Jellyfin;

/// <summary>A signed-in Jellyfin user: the server, the user's id and the access token from AuthenticateByName.</summary>
public sealed record JellyfinSession(Uri Address, string UserId, string Token);
