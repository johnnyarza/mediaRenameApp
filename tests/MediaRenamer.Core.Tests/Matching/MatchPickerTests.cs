using MediaRenamer.Core.Matching;

namespace MediaRenamer.Core.Tests.Matching;

public class MatchPickerTests
{
    private static readonly MatchCandidate BreakingBad = new(1396, "Breaking Bad", 2008, "Breaking Bad");
    private static readonly MatchCandidate Minisodes = new(5000, "Breaking Bad: Original Minisodes", 2009, null);
    private static readonly MatchCandidate DoctorWho2005 = new(57243, "Doctor Who", 2005, null);
    private static readonly MatchCandidate DoctorWho1963 = new(121, "Doctor Who", 1963, null);

    [Fact]
    public void An_exact_name_with_one_candidate_is_sure()
    {
        var pick = MatchPicker.Pick("Breaking Bad", null, [BreakingBad, Minisodes]);

        Assert.Equal(BreakingBad, pick?.Candidate);
        Assert.True(pick?.IsSure);
    }

    [Fact]
    public void Two_shows_with_the_same_name_and_no_year_take_the_first_but_are_not_sure()
    {
        var pick = MatchPicker.Pick("Doctor Who", null, [DoctorWho2005, DoctorWho1963]);

        Assert.Equal(DoctorWho2005, pick?.Candidate);
        Assert.False(pick?.IsSure);
    }

    [Fact]
    public void The_year_in_the_name_chooses_between_shows_with_the_same_name()
    {
        var pick = MatchPicker.Pick("Doctor Who", 1963, [DoctorWho2005, DoctorWho1963]);

        Assert.Equal(DoctorWho1963, pick?.Candidate);
        Assert.True(pick?.IsSure);
    }

    [Fact]
    public void The_original_name_counts_as_a_match()
    {
        var frieren = new MatchCandidate(209867, "Frieren: Beyond Journey's End", 2023, "葬送のフリーレン");
        var sousou = new MatchCandidate(209867, "Frieren: Beyond Journey's End", 2023, "Sousou no Frieren");

        var other = new MatchCandidate(1, "Frieren Shorts", 2024, null);

        Assert.True(MatchPicker.Pick("Sousou no Frieren", null, [sousou, other])?.IsSure);
        Assert.False(MatchPicker.Pick("Sousou no Frieren", null, [frieren, other])?.IsSure);
    }

    [Fact]
    public void A_single_result_is_sure_even_under_another_title()
    {
        var frieren = new MatchCandidate(209867, "Frieren: Beyond Journey's End", 2023, "葬送のフリーレン");

        Assert.True(MatchPicker.Pick("Sousou no Frieren", null, [frieren])?.IsSure);
        Assert.False(MatchPicker.Pick("Sousou no Frieren", 2019, [frieren])?.IsSure);
    }

    [Fact]
    public void A_name_that_matches_nothing_exactly_takes_the_first_result_as_a_guess()
    {
        var pick = MatchPicker.Pick("bb", null, [BreakingBad, Minisodes]);

        Assert.Equal(BreakingBad, pick?.Candidate);
        Assert.False(pick?.IsSure);
    }

    [Fact]
    public void A_year_with_no_exact_name_prefers_a_result_from_that_year()
    {
        var pick = MatchPicker.Pick("Breaking Bad Minisodes", 2009, [BreakingBad, Minisodes]);

        Assert.Equal(Minisodes, pick?.Candidate);
        Assert.False(pick?.IsSure);
    }

    [Fact]
    public void An_exact_name_from_another_year_is_not_sure()
    {
        var pick = MatchPicker.Pick("Breaking Bad", 2012, [BreakingBad]);

        Assert.Equal(BreakingBad, pick?.Candidate);
        Assert.False(pick?.IsSure);
    }

    [Fact]
    public void No_results_give_no_pick()
    {
        Assert.Null(MatchPicker.Pick("Breaking Bad", null, []));
    }
}
