namespace MediaRenamer.Core.Tracking;

/// <summary>What GET /api/status returns: enough for the desktop app's Test button to say what works.</summary>
/// <param name="ApiLevel">The tracker's <see cref="TrackerApiLevel"/>; 0 from a tracker built before levels existed.</param>
public sealed record StatusResponse(string Version, bool TmdbConfigured, IReadOnlyList<LibraryRootStatus> LibraryRoots, int ApiLevel = 0);

/// <param name="Exists">False when the folder isn't mounted into the container (check docker-compose.yml).</param>
public sealed record LibraryRootStatus(string Kind, string Path, bool Exists);
