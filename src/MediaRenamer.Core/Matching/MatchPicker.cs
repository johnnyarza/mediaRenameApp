namespace MediaRenamer.Core.Matching;

/// <summary>Chooses the search result that best fits the title (and year) read from the file names.</summary>
public static class MatchPicker
{
    /// <param name="candidates">Search results in the provider's order (most relevant first).</param>
    /// <returns>The best result, or null when there are no results.</returns>
    public static MatchPick? Pick(string title, int? year, IReadOnlyList<MatchCandidate> candidates)
    {
        if (candidates.Count == 0)
        {
            return null;
        }

        var key = TitleKey.Of(title);
        var sameName = candidates.Where(c => key.Length > 0 && (TitleKey.Of(c.Name) == key || TitleKey.Of(c.OriginalName) == key)).ToList();

        if (year is { } wanted)
        {
            // A year in the name settles remakes and reboots: "Doctor Who (2005)", "Dune (2021)".
            var sameNameAndYear = sameName.FirstOrDefault(c => c.Year == wanted);
            if (sameNameAndYear is not null)
            {
                return new MatchPick(sameNameAndYear, IsSure: true);
            }

            var sameYear = candidates.FirstOrDefault(c => c.Year == wanted);
            if (sameYear is not null)
            {
                return new MatchPick(sameYear, IsSure: false);
            }
        }

        // A single search result with no year to contradict it is the show, even when the file uses
        // another title for it ("Sousou no Frieren" for "Frieren: Beyond Journey's End").
        if (candidates.Count == 1 && year is null)
        {
            return new MatchPick(candidates[0], IsSure: true);
        }

        return sameName.Count switch
        {
            1 when year is null => new MatchPick(sameName[0], IsSure: true),
            > 0 => new MatchPick(sameName[0], IsSure: false),
            _ => new MatchPick(candidates[0], IsSure: false),
        };
    }
}
