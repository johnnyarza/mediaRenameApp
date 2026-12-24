namespace MediaRenamer.Core.Planning;

/// <summary>The episode or episodes a file holds, by season. Season 0 means specials.</summary>
public sealed record EpisodeAssignment(int Season, IReadOnlyList<int> Episodes)
{
    /// <summary>Equal when the season and every episode number match (not only the same list instance).</summary>
    public bool Equals(EpisodeAssignment? other) =>
        other is not null && Season == other.Season && Episodes.SequenceEqual(other.Episodes);

    public override int GetHashCode() => HashCode.Combine(Season, Episodes.Count, Episodes.FirstOrDefault());

    /// <summary>"S01E06" or "S01E06-E07".</summary>
    public override string ToString() => $"S{Season:00}" + string.Join("-", Episodes.Select(e => $"E{e:00}"));
}
