namespace MediaRenamer.Core.Tracking;

/// <summary>
/// How far the tracker's API has come, so the desktop app can tell a tracker that is too old for it. The tracker image
/// is built from main on every change, not from version tags, so its version number says nothing; this level does.
/// When the app starts relying on something new in the tracker (an endpoint, a field, a behaviour), raise
/// <see cref="Current"/> and set <see cref="Required"/> to it. A tracker from before levels existed reports none: 0.
/// </summary>
public static class TrackerApiLevel
{
    /// <summary>The level of this code: what a tracker built from it reports in GET /api/status.</summary>
    public const int Current = 1;

    /// <summary>The lowest tracker level this app works with.</summary>
    public const int Required = 1;

    /// <summary>Whether a tracker reporting <paramref name="level"/> is older than the app needs.</summary>
    public static bool IsOutdated(int level) => level < Required;

    /// <summary>What to do on the server, said in the app wherever an outdated tracker is mentioned.</summary>
    public const string HowToUpdate =
        "On the server, in the folder with docker-compose.yml, run docker compose pull, then docker compose up -d.";
}
