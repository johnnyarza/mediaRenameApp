namespace MediaRenamer.Core.Music;

/// <summary>The album track a file was matched to, and how sure that is.</summary>
/// <param name="Track">The track, or null when no track fits the file.</param>
/// <param name="IsSure">Its tags (track number or title) say so; false when only the file name's number or its place did.</param>
public sealed record TrackMatch(ReleaseTrack? Track, bool IsSure);
