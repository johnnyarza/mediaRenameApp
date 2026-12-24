using System.Net.Http.Json;

namespace MediaRenamer.Tracker.Notifications;

/// <summary>Publishes to an ntfy server (JSON to the server's root, so titles may have any characters).</summary>
public sealed class NtfyClient(HttpClient http)
{
    /// <param name="click">Opened when the notification is tapped, or null.</param>
    /// <exception cref="NtfyException">The server can't be reached or refused the message.</exception>
    public async Task SendAsync(NtfySettings settings, string title, string message, Uri? click, CancellationToken cancellationToken)
    {
        var server = settings.ServerUri ?? throw new NtfyException("The ntfy server isn't a web address.");
        var body = new Publish(settings.Topic!.Trim(), title, message, click?.ToString(), ["tv"]);
        try
        {
            using var response = await http.PostAsJsonAsync(server, body, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                throw new NtfyException($"{server.Authority} answered {(int)response.StatusCode} {response.ReasonPhrase}.");
            }
        }
        catch (HttpRequestException ex)
        {
            throw new NtfyException($"Couldn't reach {server.Authority}. Check the address and that ntfy is running.", ex);
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new NtfyException($"{server.Authority} didn't answer in time.", ex);
        }
    }

    private sealed record Publish(string Topic, string Title, string Message, string? Click, string[] Tags);
}
