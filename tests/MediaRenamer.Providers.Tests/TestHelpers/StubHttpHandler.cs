using System.Net;
using System.Text;

namespace MediaRenamer.Providers.Tests.TestHelpers;

/// <summary>Fake HTTP: answers requests from a queue (or one fixed answer) and remembers what was sent.</summary>
internal sealed class StubHttpHandler : HttpMessageHandler
{
    private readonly Queue<Func<HttpResponseMessage>> _responses = new();
    private Func<HttpRequestMessage, HttpResponseMessage>? _fallback;

    public List<HttpRequestMessage> Requests { get; } = [];

    /// <summary>Queues a JSON answer with the given status.</summary>
    public StubHttpHandler Returns(string json, HttpStatusCode status = HttpStatusCode.OK)
    {
        _responses.Enqueue(() => new HttpResponseMessage(status)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json"),
        });
        return this;
    }

    /// <summary>Queues a status with no useful body, plus optional headers (Retry-After).</summary>
    public StubHttpHandler Returns(HttpStatusCode status, Action<HttpResponseMessage>? configure = null)
    {
        _responses.Enqueue(() =>
        {
            var response = new HttpResponseMessage(status) { Content = new StringContent("{}") };
            configure?.Invoke(response);
            return response;
        });
        return this;
    }

    /// <summary>Queues a connection failure.</summary>
    public StubHttpHandler Fails()
    {
        _responses.Enqueue(() => throw new HttpRequestException("No route to host"));
        return this;
    }

    /// <summary>Answers every request not covered by the queue.</summary>
    public StubHttpHandler Always(Func<HttpRequestMessage, HttpResponseMessage> respond)
    {
        _fallback = respond;
        return this;
    }

    /// <summary>The body of each request sent, read before the caller disposes it (null when there was none).</summary>
    public List<string?> Bodies { get; } = [];

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests.Add(request);
        Bodies.Add(request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken));

        if (_responses.TryDequeue(out var next))
        {
            return next();
        }

        return _fallback is not null
            ? _fallback(request)
            : throw new InvalidOperationException($"No answer queued for {request.RequestUri}");
    }
}
