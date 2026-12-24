namespace MediaRenamer.Core.Tracking;

/// <summary>What GET /api/status returns: enough for the desktop app's Test button to say what works.</summary>
public sealed record StatusResponse(string Version, bool TmdbConfigured, IReadOnlyList<LibraryRootStatus> LibraryRoots);

/// <param name="Exists">False when the folder isn't mounted into the container (check docker-compose.yml).</param>
public sealed record LibraryRootStatus(string Kind, string Path, bool Exists);
