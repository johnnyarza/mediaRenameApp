namespace MediaRenamer.Core.Tracking;

/// <summary>GET /api/series/{id}: the show and all its seasons and episodes.</summary>
public sealed record SeriesDetail(SeriesSummary Series, IReadOnlyList<SeasonItem> Seasons);
