namespace MediaRenamer.Core.Tracking;

public sealed record SeasonItem(int Number, string Name, bool Monitored, IReadOnlyList<EpisodeItem> Episodes);
