using System.Net;
using System.Text.Json;
using MediaRenamer.Core.Metadata;
using MediaRenamer.Providers.Caching;

namespace MediaRenamer.Providers.Sources;

/// <summary>
/// Sends requests to a source that needs no key (TVmaze, AniList): answers come from the cache when possible,
/// requests stay within the source's limit, a busy source is tried once more, and failures become
/// <see cref="MetadataException"/>.
/// </summary>
internal sealed class SourceHttp(string sourceName, HttpClient http, IResponseCache cache, RequestPacer pacer, TimeSpan retryDelay)
{
    public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    /// <param name="cacheKey">Names the request in the cache; starts with the source's name so sources never share entries.</param>
    /// <param name="createRequest">Makes the request; called again for a retry.</param>
    public async Task<T> SendAsync<T>(string cacheKey, Func<HttpRequestMessage> createRequest, CancellationToken cancellationToken)
        where T : class
    {
        if (await cache.GetAsync(cacheKey, cancellationToken) is { } cached && Read<T>(cached) is { } fromCache)
        {
            return fromCache;
        }

        var json = await FetchAsync(createRequest, cancellationToken);
        var result = Read<T>(json)
            ?? throw new MetadataException(MetadataErrorKind.BadResponse, $"{sourceName} sent an answer the app couldn't read.");
        await cache.SetAsync(cacheKey, json, cancellationToken);
        return result;
    }

    private async Task<string> FetchAsync(Func<HttpRequestMessage> createRequest, CancellationToken cancellationToken)
    {
        MetadataException? lastError = null;
        for (var attempt = 1; attempt <= 2; attempt++)
        {
            if (attempt > 1)
            {
                await Task.Delay(retryDelay, cancellationToken);
            }

            await pacer.WaitAsync(cancellationToken);
            try
            {
                using var request = createRequest();
                using var response = await http.SendAsync(request, cancellationToken);
                if (response.IsSuccessStatusCode)
                {
                    return await response.Content.ReadAsStringAsync(cancellationToken);
                }

                lastError = new MetadataException(
                    response.StatusCode == HttpStatusCode.TooManyRequests ? MetadataErrorKind.RateLimited : MetadataErrorKind.Unavailable,
                    $"{sourceName} couldn't answer (error {(int)response.StatusCode}).");
                if (response.StatusCode != HttpStatusCode.TooManyRequests && (int)response.StatusCode < 500)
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
                lastError = Unavailable(ex);
            }
        }

        throw lastError!;
    }

    private MetadataException Unavailable(Exception inner) =>
        new(MetadataErrorKind.Unavailable, $"Couldn't reach {sourceName}.", inner);

    private static T? Read<T>(string json)
        where T : class
    {
        try
        {
            return JsonSerializer.Deserialize<T>(json, JsonOptions);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
