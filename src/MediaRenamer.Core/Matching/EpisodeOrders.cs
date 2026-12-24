using System.Globalization;
using System.Text.RegularExpressions;
using MediaRenamer.Core.Metadata;
using MediaRenamer.Core.Planning;

namespace MediaRenamer.Core.Matching;

/// <summary>
/// Reads a file's season and episode in another order TMDB keeps for the show (an episode group, such as TheTVDB's
/// seasons) and finds TMDB's own episode: Bleach "17x01" is S17E01 in TheTVDB's order and S02E01 on TMDB.
/// </summary>
public static partial class EpisodeOrders
{
    /// <summary>TMDB's types, best first: the broadcast seasons (TheTVDB's) before DVD, digital, production and story arcs.</summary>
    private static readonly int[] TypeRank = [7, 1, 3, 4, 6, 5];

    /// <summary>The orders worth looking in, best first: TheTVDB's by name, then by type. Absolute orders have no seasons.</summary>
    public static IEnumerable<EpisodeGroupSummary> Ranked(IEnumerable<EpisodeGroupSummary> groups) =>
        groups.Where(g => g.Type != EpisodeGroup.AbsoluteType && g.GroupCount > 0)
            .OrderBy(g => g.Name.Contains("tvdb", StringComparison.OrdinalIgnoreCase) ? 0 : 1)
            .ThenBy(g => Array.IndexOf(TypeRank, g.Type) is var rank and >= 0 ? rank : TypeRank.Length);

    /// <summary>
    /// TMDB's episode for <paramref name="file"/> read in the first of <paramref name="orders"/> (best first) that has
    /// its season and every one of its episodes, all in one TMDB season.
    /// </summary>
    /// <returns>TMDB's season and episodes, and the order used; null when no order has them.</returns>
    public static (EpisodeAssignment Assignment, EpisodeGroup Order)? Map(IEnumerable<EpisodeGroup> orders, EpisodeAssignment file)
    {
        foreach (var order in orders)
        {
            if (PartFor(order, file.Season) is not { } part)
            {
                continue;
            }

            var mapped = file.Episodes
                .Select(e => e >= 1 && e <= part.Episodes.Count ? part.Episodes[e - 1] : ((int Season, int Episode)?)null)
                .ToList();
            if (mapped.Any(m => m is null))
            {
                continue;
            }

            var seasons = mapped.Select(m => m!.Value.Season).Distinct().ToList();
            if (seasons.Count == 1)
            {
                return (new EpisodeAssignment(seasons[0], [.. mapped.Select(m => m!.Value.Episode)]), order);
            }
        }

        return null;
    }

    /// <summary>
    /// The part that is season <paramref name="season"/> of the order: by its name ("Season 17", "Specials"), else by its
    /// place when no part is named by number (counted from 1, or from 0 when the first part is the specials).
    /// </summary>
    private static EpisodeGroupPart? PartFor(EpisodeGroup order, int season)
    {
        var parts = order.Parts.OrderBy(p => p.Order).ToList();
        if (season == 0)
        {
            return parts.FirstOrDefault(p => IsSpecials(p.Name));
        }

        var numbered = parts.Select(p => (Part: p, Number: SeasonNumber(p.Name))).ToList();
        if (numbered.Any(n => n.Number is not null))
        {
            return numbered.FirstOrDefault(n => n.Number == season).Part;
        }

        var index = parts.Count > 0 && IsSpecials(parts[0].Name) ? season : season - 1;
        return index >= 0 && index < parts.Count ? parts[index] : null;
    }

    /// <summary>"Season 17" gives 17; a name without a season number gives null.</summary>
    private static int? SeasonNumber(string name) =>
        !IsSpecials(name) && SeasonName().Match(name) is { Success: true } m ? int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) : null;

    private static bool IsSpecials(string name) => SpecialsName().IsMatch(name);

    [GeneratedRegex(@"^\s*(?:season|series|staffel|saison|temporada|stagione)\s*0*(\d{1,3})\b", RegexOptions.IgnoreCase)]
    private static partial Regex SeasonName();

    [GeneratedRegex(@"^\s*(?:specials?|extras|season\s*0+)\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex SpecialsName();
}
