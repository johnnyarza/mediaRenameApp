namespace MediaRenamer.Core.Metadata;

/// <summary>An episode group in a show's list, before its episodes are loaded.</summary>
public sealed record EpisodeGroupSummary(string Id, string Name, int Type, int GroupCount, int EpisodeCount);
