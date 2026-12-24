using System.Security.Claims;
using MediaRenamer.Tracker.Jellyfin;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace MediaRenamer.Tracker.Web;

/// <summary>
/// Sign-in to the web pages: the Jellyfin user the tracker is connected to, checked with Jellyfin itself (PLAN 10.6).
/// Nobody else on the network can see or change the library.
/// </summary>
public sealed class WebSignIn(JellyfinConnection connection, JellyfinClient client)
{
    public const string UserIdClaim = "jellyfin-user-id";

    /// <returns>The signed-in user, or why the sign-in was refused.</returns>
    public async Task<(ClaimsPrincipal? User, string? Problem)> SignInAsync(string userName, string password, CancellationToken cancellationToken)
    {
        var (_, connectedName, _) = await connection.GetInfoAsync(cancellationToken);
        if (await connection.GetSessionAsync(cancellationToken) is not { } session)
        {
            return (null, NotConnected);
        }

        string userId;
        try
        {
            userId = await client.CheckPasswordAsync(session.Address, userName.Trim(), password, cancellationToken);
        }
        catch (JellyfinException ex)
        {
            return (null, ex.Message);
        }

        if (userId != session.UserId)
        {
            return (null, $"Sign in as {connectedName}, the Jellyfin user the tracker is connected to.");
        }

        var identity = new ClaimsIdentity(
            [new Claim(ClaimTypes.Name, connectedName ?? userName), new Claim(UserIdClaim, userId)],
            CookieAuthenticationDefaults.AuthenticationScheme);
        return (new ClaimsPrincipal(identity), null);
    }

    /// <summary>Whether a signed-in cookie still belongs to the connected Jellyfin user (not after Disconnect or another user).</summary>
    public async Task<bool> IsStillValidAsync(ClaimsPrincipal user, CancellationToken cancellationToken) =>
        await connection.GetSessionAsync(cancellationToken) is { } session && user.FindFirstValue(UserIdClaim) == session.UserId;

    public const string NotConnected =
        "The tracker isn't connected to Jellyfin yet. Connect it in the Media Renamer app: Settings > Tracker server > Jellyfin.";
}
