namespace MediaRenamer.Tracker.Data;

public sealed class Season
{
    public int Id { get; set; }

    public int SeriesId { get; set; }

    public Series Series { get; set; } = null!;

    /// <summary>0 is specials.</summary>
    public int Number { get; set; }

    public required string Name { get; set; }

    /// <summary>Unmonitored seasons don't count as missing. Specials are off by default.</summary>
    public bool Monitored { get; set; } = true;

    public List<Episode> Episodes { get; set; } = [];
}
