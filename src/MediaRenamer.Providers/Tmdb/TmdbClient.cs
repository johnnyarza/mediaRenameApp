using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using MediaRenamer.Core.Metadata;
using MediaRenamer.Providers.Caching;

namespace MediaRenamer.Providers.Tmdb;

/// <summary>
/// Sends requests to the TMDB API (v3): adds the key, saves responses in the cache, retries when TMDB is busy,
/// and turns failures into <see cref="MetadataException"/> with a message for the user.
/// </summary>
/// <remarks>
/// Accepts both kinds of credentials from TMDB's API settings page: the API key (sent as <c>api_key</c>)
/// and the API read access token (sent as a Bearer header). The key never becomes part of a cache entry.
/// </remarks>
public sealed class TmdbClient
{
    /// <summary>Base address to give the <see cref="HttpClient"/>.</summary>
    public static readonly Uri DefaultBaseAddress = new("https://api.themoviedb.org/3/");

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
    };

    private readonly HttpClient _http;
    private readonly ITmdbCredentials _credentials;
    private readonly IResponseCache _cache;
    private readonly TmdbClientOptions _options;
    private readonly SemaphoreSlim _throttle;

    /// <param name="http">An HttpClient whose BaseAddress is <see cref="DefaultBaseAddress"/>.</param>
    public TmdbClient(HttpClient http, ITmdbCredentials credentials, IResponseCache cache, TmdbClientOptions? options = null)
    {
        _http = http;
        _credentials = credentials;
        _cache = cache;
        _options = options ?? new TmdbClientOptions();
        _throttle = new SemaphoreSlim(_options.MaxConcurrentRequests);
    }

    /// <summary>
    /// Checks that TMDB accepts <paramref name="key"/> (used by the Test button in Settings).
    /// Returns normally when it does; throws <see cref="MetadataException"/> otherwise.
    /// </summary>
    public async Task TestKeyAsync(string key, CancellationToken cancellationToken = default)
    {
        key = key.Trim();
        if (key.Length == 0)
        {
            throw MissingKey();
        }

        await SendAsync("authentication", key, cancellationToken);
    }

    /// <summary>GET <paramref name="path"/> and read the JSON answer as <typeparamref name="T"/>, using the cache when possible.</summary>
    internal async Task<T> GetAsync<T>(string path, IReadOnlyDictionary<string, string?> query, CancellationToken cancellationToken)
    {
        var key = _credentials.Key?.Trim();
        if (string.IsNullOrEmpty(key))
        {
            throw MissingKey();
        }

        var relativeUrl = BuildUrl(path, query);

        var cached = await _cache.GetAsync(relativeUrl, cancellationToken);
        if (cached is not null && TryDeserialize<T>(cached, out var fromCache))
        {
            return fromCache;
        }

        var json = await SendAsync(relativeUrl, key, cancellationToken);
        if (!TryDeserialize<T>(json, out var result))
        {
            throw new MetadataException(MetadataErrorKind.BadResponse, "TMDB sent an answer the app couldn't read.");
        }

        await _cache.SetAsync(relativeUrl, json, cancellationToken);
        return result;
    }

    private async Task<string> SendAsync(string relativeUrl, string key, CancellationToken cancellationToken)
    {
        MetadataException? lastError = null;
        TimeSpan? retryAfter = null;

        for (var attempt = 1; attempt <= _options.MaxAttempts; attempt++)
        {
            if (attempt > 1)
            {
                await Task.Delay(retryAfter ?? _options.RetryDelay * (attempt - 1), cancellationToken);
                retryAfter = null;
            }

            using var request = CreateRequest(relativeUrl, key);

            await _throttle.WaitAsync(cancellationToken);
            try
            {
                using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseContentRead, cancellationToken);

                if (response.IsSuccessStatusCode)
                {
                    return await response.Content.ReadAsStringAsync(cancellationToken);
                }

                lastError = ErrorFor(response.StatusCode);
                retryAfter = RetryAfter(response);
                if (!IsWorthRetrying(response.StatusCode))
                {
                    throw lastError;
                }
            }
            catch (HttpRequestException ex)
            {
                lastError = Unavailable(ex);
            }
            catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
            {
                // HttpClient's timeout, not the user cancelling.
                lastError = Unavailable(ex);
            }
            finally
            {
                _throttle.Release();
            }
        }

        throw lastError!;
    }

    private HttpRequestMessage CreateRequest(string relativeUrl, string key)
    {
        HttpRequestMessage request;
        if (IsReadAccessToken(key))
        {
            request = new HttpRequestMessage(HttpMethod.Get, relativeUrl);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
        }
        else
        {
            var separator = relativeUrl.Contains('?') ? '&' : '?';
            request = new HttpRequestMessage(HttpMethod.Get, $"{relativeUrl}{separator}api_key={Uri.EscapeDataString(key)}");
        }

        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        return request;
    }

    /// <summary>The read access token is a JWT ("eyJ…" with dots); the API key is 32 hex characters.</summary>
    private static bool IsReadAccessToken(string key) =>
        key.StartsWith("eyJ", StringComparison.Ordinal) && key.Contains('.');

    private string BuildUrl(string path, IReadOnlyDictionary<string, string?> query)
    {
        var url = new StringBuilder(path).Append("?language=").Append(Uri.EscapeDataString(_options.Language));
        foreach (var (name, value) in query.OrderBy(p => p.Key, StringComparer.Ordinal))
        {
            if (value is not null)
            {
                url.Append('&').Append(name).Append('=').Append(Uri.EscapeDataString(value));
            }
        }

        return url.ToString();
    }

    private static MetadataException ErrorFor(HttpStatusCode status) =>
        status switch
        {
            HttpStatusCode.Unauthorized => new MetadataException(MetadataErrorKind.InvalidKey,
                "TMDB didn't accept the API key. Check it in Settings."),
            HttpStatusCode.NotFound => new MetadataException(MetadataErrorKind.NotFound,
                "TMDB has no such show, season or movie."),
            HttpStatusCode.TooManyRequests => new MetadataException(MetadataErrorKind.RateLimited,
                "TMDB is getting too many requests right now. Try again in a minute."),
            _ => new MetadataException(MetadataErrorKind.Unavailable,
                $"TMDB couldn't answer (error {(int)status}). Try again later."),
        };

    /// <summary>The wait TMDB asked for in a Retry-After header, capped at <see cref="TmdbClientOptions.MaxRetryDelay"/>.</summary>
    private TimeSpan? RetryAfter(HttpResponseMessage response) =>
        response.Headers.RetryAfter?.Delta is { } wait
            ? (wait < _options.MaxRetryDelay ? wait : _options.MaxRetryDelay)
            : null;

    private static bool IsWorthRetrying(HttpStatusCode status) =>
        status == HttpStatusCode.TooManyRequests || (int)status >= 500;

    private static MetadataException MissingKey() =>
        new(MetadataErrorKind.MissingKey, "Enter your TMDB API key in Settings first.");

    private static MetadataException Unavailable(Exception inner) =>
        new(MetadataErrorKind.Unavailable, "Couldn't reach TMDB. Check your internet connection and try again.", inner);

    private static bool TryDeserialize<T>(string json, out T result)
    {
        try
        {
            result = JsonSerializer.Deserialize<T>(json, JsonOptions)!;
            return result is not null;
        }
        catch (JsonException)
        {
            result = default!;
            return false;
        }
    }
}
