namespace MediaRenamer.Core.Metadata;

/// <summary>One season in a show's season list.</summary>
/// <param name="Number">Season number; 0 means specials.</param>
public sealed record SeasonSummary(int Number, string Name, int EpisodeCount, DateOnly? AirDate);
