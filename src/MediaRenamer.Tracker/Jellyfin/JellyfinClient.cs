using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace MediaRenamer.Tracker.Jellyfin;

/// <summary>The few Jellyfin API calls the tracker needs (checked against Jellyfin 12.4; the routes exist since 10.9).</summary>
/// <param name="pollInterval">How often a running library scan is checked; 3 seconds unless a test says otherwise.</param>
public sealed class JellyfinClient(HttpClient http, TimeSpan? pollInterval = null)
{
    private const string ClientHeader = "MediaBrowser Client=\"Media Renamer Tracker\", Device=\"Tracker\", DeviceId=\"media-renamer-tracker\", Version=\"1.0\"";

    // The web pages' sign-in uses its own device id: Jellyfin keeps one session per device, so the tracker's stays signed in.
    private const string WebClientHeader = "MediaBrowser Client=\"Media Renamer Tracker\", Device=\"Tracker web\", DeviceId=\"media-renamer-tracker-web\", Version=\"1.0\"";

    /// <summary>Signs in with a Jellyfin user. Returns the session and whether the user is an administrator (needed to start library scans).</summary>
    public async Task<(JellyfinSession Session, string UserName, bool IsAdmin)> SignInAsync(
        Uri address, string userName, string password, CancellationToken cancellationToken)
    {
        var result = await AuthenticateAsync(address, userName, password, ClientHeader, cancellationToken);
        return (new JellyfinSession(address, result.User.Id, result.AccessToken), result.User.Name, result.User.Policy?.IsAdministrator == true);
    }

    /// <summary>Checks a user name and password (signing in to the web pages), then signs that Jellyfin session out again.</summary>
    /// <returns>The user's Jellyfin id.</returns>
    public async Task<string> CheckPasswordAsync(Uri address, string userName, string password, CancellationToken cancellationToken)
    {
        var result = await AuthenticateAsync(address, userName, password, WebClientHeader, cancellationToken);
        try
        {
            var logout = new HttpRequestMessage(HttpMethod.Post, new Uri(address, "Sessions/Logout"));
            logout.Headers.TryAddWithoutValidation("Authorization", $"{WebClientHeader}, Token=\"{result.AccessToken}\"");
            using var response = await SendAsync(logout, address, cancellationToken);
        }
        catch (JellyfinException)
        {
            // Only tidying up: the session ends by itself when Jellyfin cleans old ones.
        }

        return result.User.Id;
    }

    private async Task<AuthResult> AuthenticateAsync(Uri address, string userName, string password, string header, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(address, "Users/AuthenticateByName"))
        {
            Content = JsonContent.Create(new { Username = userName, Pw = password }),
        };
        request.Headers.TryAddWithoutValidation("Authorization", header);
        using var response = await SendAsync(request, address, cancellationToken);
        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden or HttpStatusCode.BadRequest)
        {
            throw new JellyfinException("Jellyfin didn't accept this user name and password.");
        }

        await EnsureSuccessAsync(response);
        return await ReadAsync<AuthResult>(response, cancellationToken);
    }

    /// <summary>Jellyfin's version ("12.4.0") from its public info, which needs no sign-in; null when it can't be read.</summary>
    public async Task<string?> GetVersionAsync(Uri address, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await SendAsync(new HttpRequestMessage(HttpMethod.Get, new Uri(address, "System/Info/Public")), address, cancellationToken);
            return response.IsSuccessStatusCode ? (await ReadAsync<PublicInfo>(response, cancellationToken)).Version : null;
        }
        catch (JellyfinException)
        {
            return null;
        }
    }

    /// <summary>All items of one type ("Series", "Episode", "Movie") with their TMDB ids and the user's state.</summary>
    public async Task<IReadOnlyList<JellyfinItem>> GetItemsAsync(JellyfinSession session, string type, CancellationToken cancellationToken)
    {
        var path = $"Items?userId={session.UserId}&IncludeItemTypes={type}&Recursive=true&IsMissing=false&Fields=ProviderIds,Path&EnableUserData=true";
        using var response = await SendAsync(Request(HttpMethod.Get, session, path), session.Address, cancellationToken);
        await EnsureSuccessAsync(response);
        var page = await ReadAsync<ItemPage>(response, cancellationToken);
        return [.. page.Items.Select(i => new JellyfinItem(
            i.Id,
            i.SeriesId,
            i.ParentIndexNumber,
            i.IndexNumber,
            i.IndexNumberEnd,
            i.ProviderIds?.GetValueOrDefault("Tmdb") is { } tmdb && int.TryParse(tmdb, CultureInfo.InvariantCulture, out var id) ? id : null,
            i.UserData?.Played == true,
            i.UserData?.PlaybackPositionTicks ?? 0,
            i.UserData?.LastPlayedDate,
            FolderOf(i.Path)))];
    }

    /// <summary>The folder's name: the last part of a series path, the parent of a movie file ("/media/Movies/Dune (2021)/Dune (2021).mkv").</summary>
    public static string? FolderOf(string? path)
    {
        var parts = path?.Split(['/', '\\'], StringSplitOptions.RemoveEmptyEntries) ?? [];
        return parts.Length switch
        {
            0 => null,
            1 => parts[0],
            _ => Path.HasExtension(parts[^1]) ? parts[^2] : parts[^1],
        };
    }

    /// <summary>Marks an item played or unplayed, as the user would in Jellyfin.</summary>
    /// <returns>False when Jellyfin has no item with this id any more (it re-created it after a rename or rescan).</returns>
    public async Task<bool> SetPlayedAsync(JellyfinSession session, string itemId, bool played, CancellationToken cancellationToken)
    {
        var method = played ? HttpMethod.Post : HttpMethod.Delete;
        using var response = await SendAsync(Request(method, session, $"UserPlayedItems/{itemId}?userId={session.UserId}"), session.Address, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return false;
        }

        await EnsureSuccessAsync(response);
        return true;
    }

    /// <summary>Writes the played flag and resume position back to an item (after Jellyfin re-created it).</summary>
    public async Task SetUserDataAsync(JellyfinSession session, string itemId, bool played, long positionTicks, CancellationToken cancellationToken)
    {
        var request = Request(HttpMethod.Post, session, $"UserItems/{itemId}/UserData?userId={session.UserId}");
        request.Content = JsonContent.Create(new { Played = played, PlaybackPositionTicks = positionTicks });
        using var response = await SendAsync(request, session.Address, cancellationToken);
        await EnsureSuccessAsync(response);
    }

    /// <summary>Starts a scan of all Jellyfin libraries and waits (up to <paramref name="timeout"/>) until it is done.</summary>
    public async Task RefreshLibraryAsync(JellyfinSession session, TimeSpan timeout, CancellationToken cancellationToken)
    {
        using (var response = await SendAsync(Request(HttpMethod.Post, session, "Library/Refresh"), session.Address, cancellationToken))
        {
            if (response.StatusCode == HttpStatusCode.Forbidden)
            {
                throw new JellyfinException("Only a Jellyfin administrator can start a library scan. Sign in with an administrator.");
            }

            await EnsureSuccessAsync(response);
        }

        var until = DateTime.UtcNow + timeout;
        do
        {
            await Task.Delay(pollInterval ?? TimeSpan.FromSeconds(3), cancellationToken);
            using var response = await SendAsync(Request(HttpMethod.Get, session, "ScheduledTasks?isHidden=false"), session.Address, cancellationToken);
            await EnsureSuccessAsync(response);
            var tasks = await ReadAsync<List<ScheduledTask>>(response, cancellationToken);
            if (tasks.FirstOrDefault(t => t.Key == "RefreshLibrary") is not { State: "Running" or "Cancelling" })
            {
                return;
            }
        }
        while (DateTime.UtcNow < until);
    }

    private static HttpRequestMessage Request(HttpMethod method, JellyfinSession session, string path)
    {
        var request = new HttpRequestMessage(method, new Uri(session.Address, path));
        request.Headers.TryAddWithoutValidation("Authorization", $"{ClientHeader}, Token=\"{session.Token}\"");
        return request;
    }

    private async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, Uri address, CancellationToken cancellationToken)
    {
        try
        {
            using (request)
            {
                return await http.SendAsync(request, cancellationToken);
            }
        }
        catch (HttpRequestException ex)
        {
            throw new JellyfinException($"Couldn't reach Jellyfin at {address.Authority}. Check the address and that Jellyfin is running.", ex);
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new JellyfinException($"Jellyfin at {address.Authority} didn't answer in time.", ex);
        }
    }

    private static async Task EnsureSuccessAsync(HttpResponseMessage response)
    {
        if (response.StatusCode == HttpStatusCode.Unauthorized)
        {
            throw new JellyfinException("Jellyfin no longer accepts the sign-in. Connect to Jellyfin again in the app's Settings.");
        }

        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync();
            throw new JellyfinException($"Jellyfin answered {(int)response.StatusCode} {response.ReasonPhrase}. {body[..Math.Min(body.Length, 200)]}".Trim());
        }
    }

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            return await response.Content.ReadFromJsonAsync<T>(cancellationToken)
                ?? throw new JellyfinException("Jellyfin sent an empty answer.");
        }
        catch (JsonException ex)
        {
            throw new JellyfinException("Something answered at this address, but it isn't Jellyfin.", ex);
        }
    }

    private sealed record AuthResult(AuthUser User, string AccessToken);

    private sealed record PublicInfo(string? Version);

    private sealed record AuthUser(string Id, string Name, AuthPolicy? Policy);

    private sealed record AuthPolicy(bool IsAdministrator);

    private sealed record ItemPage(List<ItemDto> Items);

    private sealed record ItemDto(
        string Id,
        string? SeriesId,
        int? ParentIndexNumber,
        int? IndexNumber,
        int? IndexNumberEnd,
        Dictionary<string, string>? ProviderIds,
        string? Path,
        UserDataDto? UserData);

    private sealed record UserDataDto(bool Played, long PlaybackPositionTicks, DateTime? LastPlayedDate);

    private sealed record ScheduledTask(string? Key, string? State);
}
