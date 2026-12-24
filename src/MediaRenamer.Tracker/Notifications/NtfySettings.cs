namespace MediaRenamer.Tracker.Notifications;

/// <summary>Where phone notifications go (Settings page, Notifications card).</summary>
/// <param name="Enabled">"Phone, through ntfy" is ticked.</param>
/// <param name="Server">The ntfy server, e.g. http://192.168.1.50:8090.</param>
/// <param name="Topic">The ntfy topic the phone subscribes to.</param>
/// <param name="PageAddress">The tracker's address as the browser saw it, for the links in notifications.</param>
public sealed record NtfySettings(bool Enabled = false, string? Server = null, string? Topic = null, string? PageAddress = null)
{
    public bool CanSend => Enabled && ServerUri is not null && !string.IsNullOrWhiteSpace(Topic);

    /// <summary>The server as an address (http:// added when missing), or null when it isn't one.</summary>
    public Uri? ServerUri
    {
        get
        {
            var text = Server?.Trim().TrimEnd('/');
            if (string.IsNullOrEmpty(text))
            {
                return null;
            }

            if (!text.Contains("://", StringComparison.Ordinal))
            {
                text = "http://" + text;
            }

            return Uri.TryCreate(text + "/", UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https" ? uri : null;
        }
    }
}
