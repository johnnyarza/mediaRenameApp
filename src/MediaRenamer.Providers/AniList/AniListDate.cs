namespace MediaRenamer.Providers.AniList;

/// <summary>A date AniList may know only in part.</summary>
internal sealed record AniListDate(int? Year, int? Month = null, int? Day = null)
{
    /// <summary>The whole date, when AniList has it.</summary>
    public DateOnly? Date => Year is { } y && Month is { } m && Day is { } d && m is >= 1 and <= 12 && d >= 1 && d <= DateTime.DaysInMonth(y, m)
        ? new DateOnly(y, m, d)
        : null;
}
