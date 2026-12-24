namespace MediaRenamer.Core.Planning;

/// <summary>Where a music file is on its album, for the "S · E" column; <see cref="Disc"/> only on albums of several discs.</summary>
public sealed record TrackNumber(int? Disc, int? Track)
{
    /// <summary>"2 · 5" with a disc, "5" without, "–" without a track number.</summary>
    public override string ToString() => (Disc, Track) switch
    {
        (_, null) => "–",
        (null, { } track) => track.ToString(System.Globalization.CultureInfo.InvariantCulture),
        ({ } disc, { } track) => $"{disc} · {track}",
    };
}
