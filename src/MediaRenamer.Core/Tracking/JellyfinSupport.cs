using System.Globalization;

namespace MediaRenamer.Core.Tracking;

/// <summary>
/// The Jellyfin versions the tracker works with. 10.9 is the first with every endpoint it calls (10.8 has no
/// <c>/UserPlayedItems</c> or <c>/UserItems/{id}/UserData</c>); <see cref="TestedUpTo"/> is the newest it was checked
/// against. The desktop app itself never calls Jellyfin: it only names files and folders the way Jellyfin reads them.
/// </summary>
public static class JellyfinSupport
{
    public static readonly Version Minimum = new(10, 9);

    public static readonly Version TestedUpTo = new(12, 4);

    /// <summary>"Jellyfin 10.9 or newer (tested up to 12.4)".</summary>
    public static string Range => $"Jellyfin {Minimum} or newer (tested up to {TestedUpTo})";

    /// <summary>"12.4.0" or "10.11.11" as Jellyfin reports it; null when it can't be read.</summary>
    public static Version? Parse(string? version) =>
        Version.TryParse(version?.Trim(), out var parsed) ? parsed : null;

    /// <summary>Whether a Jellyfin version is too old for the tracker; an unknown version is given the benefit of the doubt.</summary>
    public static bool IsTooOld(string? version) => Parse(version) is { } parsed && MajorMinor(parsed) < Minimum;

    /// <summary>
    /// "Jellyfin 12.4.0: supported." / "Jellyfin 10.8.13 is too old: the tracker needs 10.9 or newer." /
    /// "Jellyfin 13.0.0 is newer than tested (12.4): it should work." Null when the version is unknown.
    /// </summary>
    public static string? Describe(string? version)
    {
        if (Parse(version) is not { } parsed)
        {
            return null;
        }

        var shown = version!.Trim();
        var majorMinor = MajorMinor(parsed);
        return majorMinor < Minimum ? $"Jellyfin {shown} is too old: the tracker needs {Minimum} or newer. Update Jellyfin."
            : majorMinor > TestedUpTo ? $"Jellyfin {shown} is newer than tested ({TestedUpTo}): it should work."
            : $"Jellyfin {shown}: supported.";
    }

    /// <summary>The message the tracker gives when asked to connect to a Jellyfin that is too old.</summary>
    public static string TooOldMessage(string version) =>
        string.Create(CultureInfo.InvariantCulture, $"Jellyfin {version.Trim()} is too old: the tracker needs Jellyfin {Minimum} or newer. Update Jellyfin, then connect again.");

    // 12.4.0 is 12.4: patch releases don't change the API.
    private static Version MajorMinor(Version version) => new(version.Major, version.Minor);
}
