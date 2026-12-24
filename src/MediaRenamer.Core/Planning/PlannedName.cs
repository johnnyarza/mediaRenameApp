namespace MediaRenamer.Core.Planning;

/// <summary>What the preview shows for one file.</summary>
/// <param name="NewName">The new file name with its extension; null when there is none (no match).</param>
/// <param name="Message">A short note under the new name: why the row needs a check, or what was converted.</param>
/// <param name="Episode">The episode the file was matched to, for the "S · E" column; null for movies.</param>
public sealed record PlannedName(RenameStatus Status, string? NewName, string? Message, EpisodeAssignment? Episode = null)
{
    /// <summary>For a music file: its disc and track number, for the "S · E" column.</summary>
    public TrackNumber? Track { get; init; }

    public static PlannedName NoMatch(string message, EpisodeAssignment? episode = null) => new(RenameStatus.NoMatch, null, message, episode);
}
