using System.Net;
using MediaRenamer.Core.Metadata;
using MediaRenamer.Providers.Tests.TestHelpers;
using MediaRenamer.Providers.Tmdb;

namespace MediaRenamer.Providers.Tests.Tmdb;

/// <summary>The client's behaviour (keys, retries, errors, cache), seen through the provider.</summary>
public class TmdbClientTests
{
    private const string EmptySearch = """{"page":1,"results":[]}""";

    [Fact]
    public async Task Sends_an_api_key_as_a_query_parameter()
    {
        var http = new StubHttpHandler().Returns(EmptySearch);

        await new TmdbMetadataProvider(TmdbTestClient.Create(http)).SearchShowsAsync("Severance", null);

        var request = Assert.Single(http.Requests);
        Assert.Contains($"api_key={TmdbTestClient.ApiKey}", request.RequestUri!.Query);
        Assert.Contains("language=en-US", request.RequestUri.Query);
        Assert.Null(request.Headers.Authorization);
    }

    [Fact]
    public async Task Sends_a_read_access_token_as_a_bearer_header()
    {
        const string token = "eyJhbGciOiJIUzI1NiJ9.eyJhdWQiOiJ0ZXN0In0.c2lnbmF0dXJl";
        var http = new StubHttpHandler().Returns(EmptySearch);

        await new TmdbMetadataProvider(TmdbTestClient.Create(http, token)).SearchShowsAsync("Severance", null);

        var request = Assert.Single(http.Requests);
        Assert.Equal("Bearer", request.Headers.Authorization?.Scheme);
        Assert.Equal(token, request.Headers.Authorization?.Parameter);
        Assert.DoesNotContain("api_key", request.RequestUri!.Query);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Asks_for_a_key_before_sending_anything(string? key)
    {
        var http = new StubHttpHandler();

        var error = await Assert.ThrowsAsync<MetadataException>(
            () => new TmdbMetadataProvider(TmdbTestClient.Create(http, key)).GetShowAsync(1));

        Assert.Equal(MetadataErrorKind.MissingKey, error.Kind);
        Assert.Empty(http.Requests);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, MetadataErrorKind.InvalidKey)]
    [InlineData(HttpStatusCode.NotFound, MetadataErrorKind.NotFound)]
    [InlineData(HttpStatusCode.BadRequest, MetadataErrorKind.Unavailable)]
    public async Task Reports_errors_that_retrying_would_not_fix_at_once(HttpStatusCode status, MetadataErrorKind kind)
    {
        var http = new StubHttpHandler().Returns(status).Returns(status).Returns(status);

        var error = await Assert.ThrowsAsync<MetadataException>(
            () => new TmdbMetadataProvider(TmdbTestClient.Create(http)).GetShowAsync(1));

        Assert.Equal(kind, error.Kind);
        Assert.Single(http.Requests);
    }

    [Fact]
    public async Task Retries_when_tmdb_is_busy()
    {
        var http = new StubHttpHandler()
            .Returns(HttpStatusCode.TooManyRequests, r => r.Headers.RetryAfter = new(TimeSpan.Zero))
            .Returns(EmptySearch);

        var results = await new TmdbMetadataProvider(TmdbTestClient.Create(http)).SearchShowsAsync("x", null);

        Assert.Empty(results);
        Assert.Equal(2, http.Requests.Count);
    }

    [Fact]
    public async Task Gives_up_after_three_busy_answers()
    {
        var http = new StubHttpHandler()
            .Returns(HttpStatusCode.TooManyRequests)
            .Returns(HttpStatusCode.TooManyRequests)
            .Returns(HttpStatusCode.TooManyRequests);

        var error = await Assert.ThrowsAsync<MetadataException>(
            () => new TmdbMetadataProvider(TmdbTestClient.Create(http)).SearchShowsAsync("x", null));

        Assert.Equal(MetadataErrorKind.RateLimited, error.Kind);
        Assert.Equal(3, http.Requests.Count);
    }

    [Fact]
    public async Task Retries_after_a_server_error_or_a_lost_connection()
    {
        var http = new StubHttpHandler()
            .Returns(HttpStatusCode.ServiceUnavailable)
            .Fails()
            .Returns(EmptySearch);

        await new TmdbMetadataProvider(TmdbTestClient.Create(http)).SearchShowsAsync("x", null);

        Assert.Equal(3, http.Requests.Count);
    }

    [Fact]
    public async Task Reports_no_connection_as_unavailable()
    {
        var http = new StubHttpHandler().Fails().Fails().Fails();

        var error = await Assert.ThrowsAsync<MetadataException>(
            () => new TmdbMetadataProvider(TmdbTestClient.Create(http)).SearchShowsAsync("x", null));

        Assert.Equal(MetadataErrorKind.Unavailable, error.Kind);
    }

    [Fact]
    public async Task Reports_an_unreadable_answer()
    {
        var http = new StubHttpHandler().Returns("<html>maintenance</html>");

        var error = await Assert.ThrowsAsync<MetadataException>(
            () => new TmdbMetadataProvider(TmdbTestClient.Create(http)).GetShowAsync(1));

        Assert.Equal(MetadataErrorKind.BadResponse, error.Kind);
    }

    [Fact]
    public async Task Answers_a_repeated_request_from_the_cache_without_the_key()
    {
        var cache = new InMemoryResponseCache();
        var http = new StubHttpHandler().Returns("""{"id":1,"name":"Show","seasons":[]}""");
        var provider = new TmdbMetadataProvider(TmdbTestClient.Create(http, cache: cache));

        await provider.GetShowAsync(1);
        var again = await provider.GetShowAsync(1);

        Assert.Equal("Show", again.Name);
        Assert.Single(http.Requests);
        var key = Assert.Single(cache.Entries.Keys);
        Assert.DoesNotContain(TmdbTestClient.ApiKey, key);
    }

    [Fact]
    public async Task Tests_a_key_against_the_authentication_endpoint()
    {
        var http = new StubHttpHandler().Returns("""{"success":true,"status_code":1}""");

        await TmdbTestClient.Create(http, key: null).TestKeyAsync(" " + TmdbTestClient.ApiKey + " ");

        var request = Assert.Single(http.Requests);
        Assert.Equal("/3/authentication", request.RequestUri!.AbsolutePath);
        Assert.Contains($"api_key={TmdbTestClient.ApiKey}", request.RequestUri.Query);
    }

    [Fact]
    public async Task Reports_a_rejected_key_when_testing()
    {
        var http = new StubHttpHandler().Returns(HttpStatusCode.Unauthorized);

        var error = await Assert.ThrowsAsync<MetadataException>(
            () => TmdbTestClient.Create(http).TestKeyAsync("wrong"));

        Assert.Equal(MetadataErrorKind.InvalidKey, error.Kind);
    }
}
