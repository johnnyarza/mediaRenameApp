using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using MediaRenamer.Core.Tracking;

namespace MediaRenamer.Providers.Tracker;

/// <summary>Talks to the tracker server. The address and key are passed in, so they can be tested before saving.</summary>
public sealed class TrackerClient(HttpClient http)
{
    public const string AccessKeyHeader = "X-Access-Key";

    /// <summary>
    /// Turns what the user typed into a server address: adds http:// when missing and drops a trailing slash.
    /// Returns null when it isn't a web address.
    /// </summary>
    public static Uri? ParseAddress(string? text)
    {
        var trimmed = text?.Trim().TrimEnd('/');
        if (string.IsNullOrEmpty(trimmed))
        {
            return null;
        }

        if (!trimmed.Contains("://", StringComparison.Ordinal))
        {
            trimmed = "http://" + trimmed;
        }

        return Uri.TryCreate(trimmed + "/", UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
            && uri.Query.Length == 0
                ? uri
                : null;
    }

    /// <summary>GET /api/status. Throws <see cref="TrackerException"/> when the server can't be used.</summary>
    public Task<StatusResponse> GetStatusAsync(Uri address, string accessKey, CancellationToken cancellationToken = default) =>
        SendAsync<StatusResponse>(address, accessKey, HttpMethod.Get, "api/status", null, cancellationToken)!;

    /// <summary>GET /api/scan: whether a library scan is running, and when the last one started and finished.</summary>
    public Task<ScanStatusResponse> GetScanAsync(Uri address, string accessKey, CancellationToken cancellationToken = default) =>
        SendAsync<ScanStatusResponse>(address, accessKey, HttpMethod.Get, "api/scan", null, cancellationToken)!;

    /// <summary>GET /api/jellyfin: whether the server is signed in to Jellyfin.</summary>
    public Task<JellyfinStatusResponse> GetJellyfinAsync(Uri address, string accessKey, CancellationToken cancellationToken = default) =>
        SendAsync<JellyfinStatusResponse>(address, accessKey, HttpMethod.Get, "api/jellyfin", null, cancellationToken)!;

    /// <summary>POST /api/jellyfin: the server signs in to Jellyfin. Throws <see cref="TrackerException"/> with Jellyfin's reason when it can't.</summary>
    public Task<JellyfinStatusResponse> ConnectJellyfinAsync(Uri address, string accessKey, JellyfinConnectRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<JellyfinStatusResponse>(address, accessKey, HttpMethod.Post, "api/jellyfin", request, cancellationToken)!;

    /// <summary>DELETE /api/jellyfin: the server forgets the Jellyfin sign-in.</summary>
    public Task DisconnectJellyfinAsync(Uri address, string accessKey, CancellationToken cancellationToken = default) =>
        SendAsync<object>(address, accessKey, HttpMethod.Delete, "api/jellyfin", null, cancellationToken);

    /// <summary>POST /api/library/changed: files in the library were renamed or moved; the server lets Jellyfin rescan and syncs.</summary>
    public Task NotifyLibraryChangedAsync(Uri address, string accessKey, CancellationToken cancellationToken = default) =>
        SendAsync<object>(address, accessKey, HttpMethod.Post, "api/library/changed", null, cancellationToken);

    /// <summary>GET /api/series: the tracked shows with their counts.</summary>
    public Task<IReadOnlyList<SeriesSummary>> GetSeriesAsync(Uri address, string accessKey, CancellationToken cancellationToken = default) =>
        SendAsync<IReadOnlyList<SeriesSummary>>(address, accessKey, HttpMethod.Get, "api/series", null, cancellationToken)!;

    /// <summary>GET /api/movies: the tracked movies.</summary>
    public Task<IReadOnlyList<MovieItem>> GetMoviesAsync(Uri address, string accessKey, CancellationToken cancellationToken = default) =>
        SendAsync<IReadOnlyList<MovieItem>>(address, accessKey, HttpMethod.Get, "api/movies", null, cancellationToken)!;

    /// <summary>GET /api/notifications: the notifications made after the one with id <paramref name="after"/>, newest first.</summary>
    public Task<IReadOnlyList<NotificationItem>> GetNotificationsAsync(Uri address, string accessKey, int after, CancellationToken cancellationToken = default) =>
        SendAsync<IReadOnlyList<NotificationItem>>(address, accessKey, HttpMethod.Get, $"api/notifications?after={after}", null, cancellationToken)!;

    /// <returns>The answer read as <typeparamref name="T"/>; null for <see cref="object"/> (answer not read).</returns>
    private async Task<T?> SendAsync<T>(Uri address, string accessKey, HttpMethod method, string path, object? body, CancellationToken cancellationToken)
        where T : class
    {
        using var request = new HttpRequestMessage(method, new Uri(address, path));
        request.Headers.Add(AccessKeyHeader, accessKey);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        try
        {
            using var response = await http.SendAsync(request, cancellationToken);
            if (response.StatusCode == HttpStatusCode.Unauthorized)
            {
                throw new TrackerException(TrackerErrorKind.WrongAccessKey,
                    "The server didn't accept the access key. Copy TRACKER_ACCESS_KEY from the server's .env file.");
            }

            if (response.StatusCode == HttpStatusCode.BadRequest
                && await response.Content.ReadFromJsonAsync<Problem>(cancellationToken) is { Detail: { } detail })
            {
                throw new TrackerException(TrackerErrorKind.Refused, detail);
            }

            if (!response.IsSuccessStatusCode)
            {
                throw new TrackerException(TrackerErrorKind.Unreachable,
                    $"The server answered {(int)response.StatusCode} {response.ReasonPhrase}. Check the address and port, and that the server is up to date.");
            }

            if (typeof(T) == typeof(object))
            {
                return null;
            }

            return await response.Content.ReadFromJsonAsync<T>(Json, cancellationToken)
                ?? throw new TrackerException(TrackerErrorKind.Unreachable, "The server sent an empty answer.");
        }
        catch (HttpRequestException ex)
        {
            throw new TrackerException(TrackerErrorKind.Unreachable,
                $"Couldn't reach {address.Authority}. Check the address, the port and that the container is running.", ex);
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TrackerException(TrackerErrorKind.Unreachable, $"{address.Authority} didn't answer in time.", ex);
        }
        catch (JsonException ex)
        {
            throw new TrackerException(TrackerErrorKind.Unreachable,
                "Something answered at this address, but it isn't the Media Renamer tracker.", ex);
        }
    }

    /// <summary>The server sends enums as text ("InLibrary").</summary>
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    private sealed record Problem(string? Detail);
}
