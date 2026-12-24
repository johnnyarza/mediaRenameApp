namespace MediaRenamer.Tracker.Data;

/// <summary>Links a file to an episode. One file can hold two episodes (S01E01-E02).</summary>
public sealed class EpisodeFile
{
    public int EpisodeId { get; set; }

    public Episode Episode { get; set; } = null!;

    public int MediaFileId { get; set; }

    public MediaFile MediaFile { get; set; } = null!;
}
