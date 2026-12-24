namespace MediaRenamer.Core.Metadata;

/// <summary>One episode: the source of the "{Title}" in new file names.</summary>
/// <param name="AirDate">First air date; null when not announced yet.</param>
public sealed record EpisodeInfo(int Season, int Number, string Title, DateOnly? AirDate);
