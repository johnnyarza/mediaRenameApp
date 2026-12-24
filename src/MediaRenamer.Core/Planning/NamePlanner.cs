using MediaRenamer.Core.Matching;
using MediaRenamer.Core.Metadata;
using MediaRenamer.Core.Naming;
using MediaRenamer.Core.Parsing;
using MediaRenamer.Core.Settings;

namespace MediaRenamer.Core.Planning;

/// <summary>Works out the new name and the status chip of each file in the rename preview.</summary>
public static class NamePlanner
{
    /// <param name="getSeason">Loads one season's episodes (the app caches these per batch).</param>
    /// <param name="getOrders">
    /// The other episode orders TMDB keeps for the show, best first (see <see cref="EpisodeOrders"/>); asked only when TMDB
    /// has no such season or episode as the name says. Null to never ask.
    /// </param>
    /// <exception cref="MetadataException">Loading a season failed (no connection, bad key…).</exception>
    public static async Task<PlannedName> PlanEpisodeAsync(
        EpisodePlanInput input,
        Func<int, CancellationToken, Task<SeasonDetails>> getSeason,
        CancellationToken cancellationToken = default,
        Func<CancellationToken, Task<IReadOnlyList<EpisodeGroup>>>? getOrders = null)
    {
        var parsed = input.Parsed;
        var show = input.Show;
        var isAbsolute = input.Manual is null && parsed.Numbering == EpisodeNumbering.Absolute;

        string? problem = null;
        string? partNote = null;
        EpisodeAssignment? assignment;
        if (input.Manual is null && input.Part is { } part && InPart(parsed, part) is { } inPart)
        {
            assignment = inPart;
            var named = parsed.Episodes.Count > 1 ? $"Episodes {parsed.Episodes[0]}–{parsed.Episodes[^1]}" : $"Episode {parsed.Episodes[0]}";
            partNote = $"{named} of {part.Source}'s \"{part.Title}\" is {assignment} on TMDB. Check it.";
        }
        else
        {
            assignment = input.Manual ?? FromName(parsed, show, out problem);
        }

        if (assignment is null)
        {
            return PlannedName.NoMatch(problem ?? "No episode found.");
        }

        var season = show.Seasons.Any(s => s.Number == assignment.Season)
            ? await getSeason(assignment.Season, cancellationToken).ConfigureAwait(false)
            : null;

        // "17x01" for Bleach is TheTVDB's season 17; TMDB has it as S02E01. Another order TMDB keeps can say so.
        string? orderNote = null;
        if ((season is null || !HasAll(season, assignment))
            && partNote is null && getOrders is not null && input.Manual is null && parsed.Numbering == EpisodeNumbering.Seasonal
            && EpisodeOrders.Map(await getOrders(cancellationToken).ConfigureAwait(false), assignment) is { } found
            && show.Seasons.Any(s => s.Number == found.Assignment.Season))
        {
            var other = await getSeason(found.Assignment.Season, cancellationToken).ConfigureAwait(false);
            if (HasAll(other, found.Assignment))
            {
                orderNote = $"{assignment} in the name is {found.Assignment} on TMDB (its \"{found.Order.Name}\" order). Check it.";
                assignment = found.Assignment;
                season = other;
            }
        }

        if (season is null)
        {
            return PlannedName.NoMatch(
                assignment.Season == 0 ? "TMDB lists no specials for this show." : $"TMDB lists no season {assignment.Season} for this show.",
                assignment);
        }

        var episodes = new List<EpisodeInfo>();
        foreach (var number in assignment.Episodes)
        {
            var episode = season.Episodes.FirstOrDefault(e => e.Number == number);
            if (episode is null)
            {
                return PlannedName.NoMatch($"{new EpisodeAssignment(assignment.Season, [number])} isn't in TMDB's episode list.", assignment);
            }

            episodes.Add(episode);
        }

        var keepAbsolute = isAbsolute && input.Numbering == ShowNumbering.KeepAbsolute;
        // A part's own numbers aren't the show's: kept absolute, they are counted over the whole show.
        IReadOnlyList<int> absolute = partNote is null
            ? parsed.Episodes
            : [.. assignment.Episodes.Select(e => AbsoluteEpisodes.ToAbsolute(assignment.Season, e, show.Seasons) ?? e)];
        var values = new TemplateValues
        {
            Show = show.Name,
            Year = show.Year,
            Season = keepAbsolute ? 1 : assignment.Season,
            Episodes = keepAbsolute ? absolute : assignment.Episodes,
            Absolute = isAbsolute ? absolute[0] : AbsoluteEpisodes.ToAbsolute(assignment.Season, assignment.Episodes[0], show.Seasons),
            Title = MediaNamer.EpisodeTitle(episodes),
            Resolution = parsed.Resolution,
        };
        var newName = MediaNamer.EpisodeFile(input.Naming, values, parsed.Extension);

        var (status, message) = Review(input, assignment, isAbsolute, orderNote ?? partNote);
        if (message is null && string.Equals(newName, input.CurrentName, StringComparison.Ordinal))
        {
            message = "Already has this name.";
        }

        return new PlannedName(status, newName, message, assignment);
    }

    /// <summary>Plans a movie file. Movies need no episode lookup, so this is not async.</summary>
    public static PlannedName PlanMovie(string currentName, ParsedName parsed, MovieSummary movie, bool matchIsSure, NamingSettings naming)
    {
        var values = new TemplateValues { Title = movie.Title, Year = movie.Year, Resolution = parsed.Resolution };
        // Jellyfin shows files named "Movie (2010) - Director's Cut" as versions of one movie, and joins "- part1", "- part2".
        var suffix = (parsed.Edition is { } edition ? $" - {edition}" : string.Empty)
            + (parsed.Part is { } part ? $" - part{part}" : string.Empty);
        var newName = MediaNamer.MovieFile(naming, values, suffix + parsed.Extension);

        if (!matchIsSure)
        {
            return new PlannedName(RenameStatus.Check, newName, "The movie was matched by a guess. Check it, or use Change match.");
        }

        return new PlannedName(RenameStatus.Ready, newName, newName == currentName ? "Already has this name." : null);
    }

    /// <summary>The episode read from the file name, with absolute numbers turned into season and episode.</summary>
    private static EpisodeAssignment? FromName(ParsedName parsed, ShowDetails show, out string? problem)
    {
        problem = null;
        switch (parsed.Numbering)
        {
            case EpisodeNumbering.Seasonal when parsed.Season is { } season && parsed.Episodes.Count > 0:
                return new EpisodeAssignment(season, parsed.Episodes);

            case EpisodeNumbering.Absolute when parsed.Episodes.Count > 0:
                var converted = parsed.Episodes.Select(e => (Absolute: e, Seasonal: AbsoluteEpisodes.ToSeasonal(e, show.Seasons))).ToList();
                var past = converted.FindIndex(c => c.Seasonal is null);
                if (past >= 0)
                {
                    problem = $"Episode {converted[past].Absolute} is past the last episode TMDB lists.";
                    return null;
                }

                // A multi-episode file ("- 12-13") gets one name, so all its episodes must be in the same season.
                var seasons = converted.Select(c => c.Seasonal!.Value.Season).Distinct().ToList();
                if (seasons.Count > 1)
                {
                    problem = $"Episodes {parsed.Episodes[0]}–{parsed.Episodes[^1]} span seasons {seasons[0]} and {seasons[^1]} on TMDB. Use Edit episode to pick one.";
                    return null;
                }

                return new EpisodeAssignment(seasons[0], [.. converted.Select(c => c.Seasonal!.Value.Episode)]);

            default:
                problem = "No episode number in the name. Use Edit episode to pick one.";
                return null;
        }
    }

    /// <summary>
    /// The episode of a part of the show: "- 05" or "S01E05" in the name is the part's fifth episode. Null for numbers in
    /// another season, which are the show's own.
    /// </summary>
    private static EpisodeAssignment? InPart(ParsedName parsed, ShowPart part)
    {
        var counts = parsed.Episodes.Count > 0 && parsed.Numbering switch
        {
            EpisodeNumbering.Absolute => true,
            EpisodeNumbering.Seasonal => parsed.Season == 1 && part.Season != 1,
            _ => false,
        };
        return counts ? new EpisodeAssignment(part.Season, [.. parsed.Episodes.Select(part.Episode)]) : null;
    }

    private static bool HasAll(SeasonDetails season, EpisodeAssignment assignment) =>
        assignment.Episodes.All(n => season.Episodes.Any(e => e.Number == n));

    private static (RenameStatus Status, string? Message) Review(EpisodePlanInput input, EpisodeAssignment assignment, bool isAbsolute, string? orderNote)
    {
        if (input.Manual is not null)
        {
            return (RenameStatus.Ready, null);
        }

        if (!input.MatchIsSure)
        {
            return (RenameStatus.Check, "The show was matched by a guess. Check it, or use Change match.");
        }

        if (orderNote is not null)
        {
            return (RenameStatus.Check, orderNote);
        }

        if (isAbsolute)
        {
            var converted = $"Episode {input.Parsed.Episodes[0]} is {assignment} on TMDB.";
            return input.Numbering == ShowNumbering.NotChosen
                ? (RenameStatus.Check, converted + " Choose the numbering for this show above.")
                : (RenameStatus.Ready, input.Numbering == ShowNumbering.ConvertToSeason ? converted : null);
        }

        if (input.Parsed.Confidence == ParseConfidence.Guess)
        {
            return (RenameStatus.Check, $"Read as {assignment} from the name. Check that it's right.");
        }

        return (RenameStatus.Ready, null);
    }
}
