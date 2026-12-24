using MediaRenamer.Core.Matching;
using MediaRenamer.Core.Metadata;
using MediaRenamer.Core.Parsing;
using MediaRenamer.Core.Settings;

namespace MediaRenamer.Core.Planning;

/// <summary>Everything <see cref="NamePlanner.PlanEpisodeAsync"/> needs for one file of a matched show.</summary>
public sealed record EpisodePlanInput
{
    /// <summary>Current file name with extension, to notice files that already have the right name.</summary>
    public required string CurrentName { get; init; }

    public required ParsedName Parsed { get; init; }

    public required ShowDetails Show { get; init; }

    /// <summary>False when the show was picked by a guess: the rows are then shown as "Check".</summary>
    public bool MatchIsSure { get; init; } = true;

    /// <summary>The episode the user chose in "Edit episode"; it replaces what was read from the name.</summary>
    public EpisodeAssignment? Manual { get; init; }

    public ShowNumbering Numbering { get; init; } = ShowNumbering.ConvertToSeason;

    /// <summary>
    /// The files are this part of the show (an AniList sequel): their episode numbers, absolute or as season 1, count from
    /// the part's first episode on TMDB.
    /// </summary>
    public ShowPart? Part { get; init; }

    public required NamingSettings Naming { get; init; }
}
