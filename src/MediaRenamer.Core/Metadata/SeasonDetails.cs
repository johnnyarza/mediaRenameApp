namespace MediaRenamer.Core.Metadata;

/// <summary>One season with its episodes.</summary>
public sealed record SeasonDetails(int ShowId, int Number, string Name, IReadOnlyList<EpisodeInfo> Episodes);
