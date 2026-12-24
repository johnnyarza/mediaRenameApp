namespace MediaRenamer.Core.Tracking;

/// <summary>POST /api/episodes/{id}/watched and /api/movies/{id}/watched.</summary>
public sealed record WatchedRequest(bool Watched);
