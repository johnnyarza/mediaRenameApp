using System.Security.Cryptography;
using System.Text;
using MediaRenamer.Providers.Tracker;
using Microsoft.Extensions.Options;

namespace MediaRenamer.Tracker.Api;

/// <summary>Lets an API call through only with the right access key in the <c>X-Access-Key</c> header.</summary>
public sealed class AccessKeyFilter(IOptions<TrackerOptions> options) : IEndpointFilter
{
    public const string HeaderName = TrackerClient.AccessKeyHeader;

    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var sent = context.HttpContext.Request.Headers[HeaderName].ToString();
        var expected = options.Value.AccessKey;

        // Compared in constant time, so the key can't be guessed from how long the answer takes.
        return CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(sent), Encoding.UTF8.GetBytes(expected))
            ? await next(context)
            : Results.Problem("Wrong or missing access key.", statusCode: StatusCodes.Status401Unauthorized);
    }
}
