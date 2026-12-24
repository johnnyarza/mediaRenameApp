namespace MediaRenamer.Tracker.Data;

public sealed class Episode : IWatchable
{
    public int Id { get; set; }

    public int SeasonId { get; set; }

    public Season Season { get; set; } = null!;

    public int Number { get; set; }

    public required string Title { get; set; }

    /// <summary>A date only, in the country where the show airs. Null when TMDB doesn't know it yet.</summary>
    public DateOnly? AirDate { get; set; }

    public bool Monitored { get; set; } = true;

    public List<EpisodeFile> Files { get; set; } = [];

    public bool Watched { get; set; }

    public DateTime? WatchedAt { get; set; }

    public long PositionTicks { get; set; }

    public string? JellyfinId { get; set; }

    public bool WatchPending { get; set; }

    /// <summary>When a notification said this episode aired; null until then, so it is never notified twice.</summary>
    public DateTime? NotifiedAt { get; set; }
}
