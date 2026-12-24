namespace MediaRenamer.Core.Tracking;

/// <summary>POST /api/jellyfin: sign in with a Jellyfin user. The password isn't kept, only the access token Jellyfin returns.</summary>
/// <param name="Address">Jellyfin as the tracker reaches it, for example http://192.168.1.50:8096.</param>
public sealed record JellyfinConnectRequest(string Address, string UserName, string Password);
