using MediaRenamer.Core.Metadata;
using MediaRenamer.Core.Parsing;
using MediaRenamer.Core.Planning;
using MediaRenamer.Core.Settings;

namespace MediaRenamer.Core.Tests.Planning;

public class NamePlannerTests
{
    private static readonly NamingSettings Jellyfin = new();

    private static readonly ShowDetails BreakingBad = new(1396, "Breaking Bad", 2008, null,
    [
        new SeasonSummary(0, "Specials", 1, null),
        new SeasonSummary(1, "Season 1", 7, null),
        new SeasonSummary(2, "Season 2", 13, null),
    ]);

    private static readonly Dictionary<int, SeasonDetails> Seasons = new()
    {
        [0] = new SeasonDetails(1396, 0, "Specials", [new EpisodeInfo(0, 1, "Good Cop / Bad Cop", null)]),
        [1] = new SeasonDetails(1396, 1, "Season 1",
        [
            new EpisodeInfo(1, 1, "Pilot", null),
            new EpisodeInfo(1, 2, "Cat's in the Bag...", null),
            new EpisodeInfo(1, 6, "Crazy Handful of Nothin'", null),
            new EpisodeInfo(1, 7, "A No-Rough-Stuff-Type Deal", null),
        ]),
        [2] = new SeasonDetails(1396, 2, "Season 2", [new EpisodeInfo(2, 1, "Seven Thirty-Seven", null)]),
    };

    private static Task<SeasonDetails> GetSeason(int season, CancellationToken _) => Task.FromResult(Seasons[season]);

    private static Task<PlannedName> Plan(string fileName, Func<EpisodePlanInput, EpisodePlanInput>? change = null)
    {
        var input = new EpisodePlanInput
        {
            CurrentName = fileName,
            Parsed = FileNameParser.Parse(fileName),
            Show = BreakingBad,
            Naming = Jellyfin,
        };
        return NamePlanner.PlanEpisodeAsync(change?.Invoke(input) ?? input, GetSeason);
    }

    /// <summary>TheTVDB counts Breaking Bad's second season as seasons 2 and 3 here, so "S03E01" is TMDB's S02E01.</summary>
    private static Task<IReadOnlyList<EpisodeGroup>> TvdbOrder(CancellationToken _) => Task.FromResult<IReadOnlyList<EpisodeGroup>>(
    [
        new EpisodeGroup("g", "TVDB Order", 7,
        [
            new EpisodeGroupPart("Season 1", 1, [(1, 1), (1, 2)]),
            new EpisodeGroupPart("Season 2", 2, [(1, 6), (1, 7)]),
            new EpisodeGroupPart("Season 3", 3, [(2, 1)]),
        ]),
    ]);

    private static Task<PlannedName> PlanWithOrders(string fileName, Func<EpisodePlanInput, EpisodePlanInput>? change = null)
    {
        var input = new EpisodePlanInput
        {
            CurrentName = fileName,
            Parsed = FileNameParser.Parse(fileName),
            Show = BreakingBad,
            Naming = Jellyfin,
        };
        return NamePlanner.PlanEpisodeAsync(change?.Invoke(input) ?? input, GetSeason, CancellationToken.None, TvdbOrder);
    }

    [Fact]
    public async Task A_season_TMDB_lacks_is_read_in_another_order_TMDB_keeps_and_is_to_check()
    {
        var plan = await PlanWithOrders("Breaking Bad - 3x01.mkv");

        Assert.Equal(RenameStatus.Check, plan.Status);
        Assert.Equal("Breaking Bad - S02E01 - Seven Thirty-Seven.mkv", plan.NewName);
        Assert.Equal(new EpisodeAssignment(2, [1]), plan.Episode);
        Assert.Equal("S03E01 in the name is S02E01 on TMDB (its \"TVDB Order\" order). Check it.", plan.Message);
    }

    [Fact]
    public async Task Another_order_is_only_asked_when_TMDB_has_no_such_episode()
    {
        var onTmdb = await PlanWithOrders("Breaking Bad - S02E01.mkv");
        var missingEpisode = await PlanWithOrders("Breaking Bad - S01E04.mkv");
        var manual = await PlanWithOrders("Breaking Bad - 3x01.mkv", i => i with { Manual = new EpisodeAssignment(3, [1]) });

        Assert.Equal(("Breaking Bad - S02E01 - Seven Thirty-Seven.mkv", RenameStatus.Ready), (onTmdb.NewName, onTmdb.Status));
        Assert.Equal(RenameStatus.NoMatch, missingEpisode.Status); // TheTVDB's season 1 has no episode 4 either.
        Assert.Equal("S01E04 isn't in TMDB's episode list.", missingEpisode.Message);
        Assert.Equal(RenameStatus.NoMatch, manual.Status);
    }

    [Fact]
    public async Task Without_other_orders_a_season_TMDB_lacks_has_no_match()
    {
        var plan = await Plan("Breaking Bad - 3x01.mkv");

        Assert.Equal(RenameStatus.NoMatch, plan.Status);
        Assert.Equal("TMDB lists no season 3 for this show.", plan.Message);
    }

    [Fact]
    public async Task A_clear_episode_is_ready_with_the_title_from_TMDB()
    {
        var plan = await Plan("Breaking.Bad.S01E01.1080p.BluRay.x264-GRP.mkv");

        Assert.Equal(RenameStatus.Ready, plan.Status);
        Assert.Equal("Breaking Bad - S01E01 - Pilot.mkv", plan.NewName);
        Assert.Equal(new EpisodeAssignment(1, [1]), plan.Episode);
        Assert.Null(plan.Message);
    }

    [Fact]
    public async Task A_guessed_episode_needs_a_check()
    {
        var plan = await Plan("bb.106.crazy.handful.mkv");

        Assert.Equal(RenameStatus.Check, plan.Status);
        Assert.Equal("Breaking Bad - S01E06 - Crazy Handful of Nothin'.mkv", plan.NewName);
        Assert.Contains("S01E06", plan.Message);
    }

    [Fact]
    public async Task A_two_episode_file_gets_both_titles()
    {
        var plan = await Plan("Breaking.Bad.S01E06E07.mkv");

        Assert.Equal("Breaking Bad - S01E06-E07 - Crazy Handful of Nothin' & A No-Rough-Stuff-Type Deal.mkv", plan.NewName);
    }

    [Fact]
    public async Task An_episode_TMDB_does_not_list_is_no_match()
    {
        var plan = await Plan("Breaking.Bad.S01E05.mkv");

        Assert.Equal(RenameStatus.NoMatch, plan.Status);
        Assert.Null(plan.NewName);
        Assert.Equal("S01E05 isn't in TMDB's episode list.", plan.Message);
    }

    [Fact]
    public async Task A_season_TMDB_does_not_list_is_no_match()
    {
        var plan = await Plan("Breaking.Bad.S09E01.mkv");

        Assert.Equal(RenameStatus.NoMatch, plan.Status);
        Assert.Equal("TMDB lists no season 9 for this show.", plan.Message);
    }

    [Fact]
    public async Task A_file_without_an_episode_number_is_no_match()
    {
        var plan = await Plan("Breaking.Bad.Extras.Featurette.mkv");

        Assert.Equal(RenameStatus.NoMatch, plan.Status);
        Assert.Contains("Edit episode", plan.Message);
    }

    [Fact]
    public async Task The_users_choice_replaces_what_was_read_and_is_ready()
    {
        var plan = await Plan("Breaking.Bad.Extras.Featurette.mkv", i => i with { Manual = new EpisodeAssignment(0, [1]) });

        Assert.Equal(RenameStatus.Ready, plan.Status);
        Assert.Equal("Breaking Bad - S00E01 - Good Cop - Bad Cop.mkv", plan.NewName);
    }

    [Fact]
    public async Task A_guessed_show_needs_a_check()
    {
        var plan = await Plan("Breaking.Bad.S01E01.mkv", i => i with { MatchIsSure = false });

        Assert.Equal(RenameStatus.Check, plan.Status);
        Assert.Contains("Change match", plan.Message);
    }

    [Fact]
    public async Task A_file_that_already_has_the_name_says_so()
    {
        var plan = await Plan("Breaking Bad - S02E01 - Seven Thirty-Seven.mkv");

        Assert.Equal(RenameStatus.Ready, plan.Status);
        Assert.Equal("Already has this name.", plan.Message);
    }

    [Fact]
    public async Task Absolute_numbers_become_season_and_episode()
    {
        var plan = await Plan("[SubsPlease] Breaking Bad - 08 (1080p) [ABCD1234].mkv");

        Assert.Equal(RenameStatus.Ready, plan.Status);
        Assert.Equal("Breaking Bad - S02E01 - Seven Thirty-Seven.mkv", plan.NewName);
        Assert.Equal("Episode 8 is S02E01 on TMDB.", plan.Message);
    }

    [Fact]
    public async Task An_absolute_multi_episode_file_across_two_seasons_is_not_matched()
    {
        var plan = await Plan("[Group] Breaking Bad - 07-08 [1080p].mkv");

        Assert.Equal(RenameStatus.NoMatch, plan.Status);
        Assert.Equal("Episodes 7–8 span seasons 1 and 2 on TMDB. Use Edit episode to pick one.", plan.Message);
    }

    [Fact]
    public async Task Absolute_numbers_can_be_kept()
    {
        var plan = await Plan("[SubsPlease] Breaking Bad - 08 (1080p) [ABCD1234].mkv", i => i with { Numbering = ShowNumbering.KeepAbsolute });

        Assert.Equal(RenameStatus.Ready, plan.Status);
        Assert.Equal("Breaking Bad - S01E08 - Seven Thirty-Seven.mkv", plan.NewName);
    }

    [Fact]
    public async Task Absolute_numbers_need_a_check_until_the_numbering_is_chosen()
    {
        var plan = await Plan("[SubsPlease] Breaking Bad - 08 (1080p) [ABCD1234].mkv", i => i with { Numbering = ShowNumbering.NotChosen });

        Assert.Equal(RenameStatus.Check, plan.Status);
        Assert.Contains("Choose the numbering", plan.Message);
    }

    [Fact]
    public async Task An_absolute_number_past_the_end_is_no_match()
    {
        var plan = await Plan("[SubsPlease] Breaking Bad - 99 (1080p).mkv");

        Assert.Equal(RenameStatus.NoMatch, plan.Status);
        Assert.Equal("Episode 99 is past the last episode TMDB lists.", plan.Message);
    }

    [Fact]
    public void A_movie_gets_its_title_and_year()
    {
        var movie = new MovieSummary(693134, "Dune: Part Two", 2024, null, null, null);
        var name = "Dune.Part.Two.2024.2160p.WEB-DL.mkv";

        var plan = NamePlanner.PlanMovie(name, FileNameParser.Parse(name), movie, matchIsSure: true, Jellyfin);

        Assert.Equal(RenameStatus.Ready, plan.Status);
        Assert.Equal("Dune - Part Two (2024).mkv", plan.NewName);
    }

    [Theory]
    [InlineData("Aliens.1986.Directors.Cut.720p.mkv", "Aliens (1986) - Director's Cut.mkv")]
    [InlineData("Aliens.1986.DVDRip.CD2.avi", "Aliens (1986) - part2.avi")]
    public void A_movie_keeps_its_edition_and_part_the_way_Jellyfin_reads_them(string name, string expected)
    {
        var movie = new MovieSummary(679, "Aliens", 1986, null, null, null);

        var plan = NamePlanner.PlanMovie(name, FileNameParser.Parse(name), movie, matchIsSure: true, Jellyfin);

        Assert.Equal(expected, plan.NewName);
    }

    [Fact]
    public void A_guessed_movie_needs_a_check()
    {
        var movie = new MovieSummary(1, "Dune", 2021, null, null, null);

        var plan = NamePlanner.PlanMovie("dune.mkv", FileNameParser.Parse("dune.mkv"), movie, matchIsSure: false, Jellyfin);

        Assert.Equal(RenameStatus.Check, plan.Status);
    }
}
