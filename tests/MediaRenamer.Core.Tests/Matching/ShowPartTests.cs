using MediaRenamer.Core.Matching;
using MediaRenamer.Core.Metadata;
using MediaRenamer.Core.Parsing;
using MediaRenamer.Core.Planning;
using MediaRenamer.Core.Settings;

namespace MediaRenamer.Core.Tests.Matching;

/// <summary>
/// AniList lists Bleach's Thousand-Year Blood War as four shows of 13, 13, 14 and 10 episodes; TMDB has them as Bleach
/// season 2, 50 episodes (start dates from AniList, December 2026).
/// </summary>
public class ShowPartTests
{
    internal static readonly ShowDetails Bleach = new(30984, "Bleach", 2004, null,
    [
        new SeasonSummary(0, "Specials", 2, null),
        new SeasonSummary(1, "Season 1", 366, new DateOnly(2004, 10, 5)),
        new SeasonSummary(2, "Thousand-Year Blood War", 50, new DateOnly(2022, 10, 11)),
    ]);

    internal static readonly SeasonDetails BloodWar = new(30984, 2, "Thousand-Year Blood War",
    [
        .. Weekly(1, 13, new DateOnly(2022, 10, 11)),
        .. Weekly(14, 13, new DateOnly(2023, 7, 8)),
        .. Weekly(27, 14, new DateOnly(2024, 10, 5)),
        .. Weekly(41, 10, new DateOnly(2026, 7, 25)),
    ]);

    internal static readonly SeasonDetails FirstSeason = new(30984, 1, "Season 1", [.. Weekly(1, 366, new DateOnly(2004, 10, 5))]);

    public List<int> SeasonsLoaded { get; } = [];

    internal static IEnumerable<EpisodeInfo> Weekly(int first, int count, DateOnly from) =>
        Enumerable.Range(0, count).Select(i => new EpisodeInfo(2, first + i, $"Episode {first + i}", from.AddDays(7 * i)));

    private Task<SeasonDetails> GetSeason(int season, CancellationToken _)
    {
        SeasonsLoaded.Add(season);
        return Task.FromResult(season == 2 ? BloodWar : FirstSeason);
    }

    private static OtherListing Listing(string title, DateOnly? start, int? year = null) =>
        new(1, [title], year ?? start?.Year, null, null) { StartDate = start };

    [Theory]
    [InlineData("BLEACH: Thousand-Year Blood War", 2022, 10, 11, 1)]
    [InlineData("BLEACH: Thousand-Year Blood War - The Separation", 2023, 7, 8, 14)]
    [InlineData("BLEACH: Thousand-Year Blood War - The Conflict", 2024, 10, 6, 27)] // A day apart from TMDB.
    [InlineData("BLEACH: Thousand-Year Blood War - The Calamity", 2026, 7, 25, 41)]
    public async Task A_part_starts_at_the_episode_that_aired_that_day(string title, int year, int month, int day, int first)
    {
        var part = await ShowParts.FindAsync(Bleach, Listing(title, new DateOnly(year, month, day)), "AniList", GetSeason);

        Assert.Equal(new ShowPart(2, first, title, "AniList"), part);
        Assert.Equal([2], SeasonsLoaded);
    }

    [Fact]
    public async Task No_episode_that_aired_near_the_start_means_no_part()
    {
        Assert.Null(await ShowParts.FindAsync(Bleach, Listing("Something", new DateOnly(2020, 1, 1)), "AniList", GetSeason));
    }

    [Fact]
    public async Task With_only_a_year_the_season_that_started_that_year_is_taken_from_its_start()
    {
        Assert.Equal(1, (await ShowParts.FindAsync(Bleach, Listing("BLEACH: Thousand-Year Blood War", null, 2022), "AniList", GetSeason))?.FirstEpisode);
        Assert.Null(await ShowParts.FindAsync(Bleach, Listing("BLEACH: Thousand-Year Blood War", null, 2023), "AniList", GetSeason));
    }

    private static Task<PlannedName> Plan(string fileName, ShowPart? part, ShowNumbering numbering = ShowNumbering.ConvertToSeason) =>
        NamePlanner.PlanEpisodeAsync(
            new EpisodePlanInput
            {
                CurrentName = fileName,
                Parsed = FileNameParser.Parse(fileName),
                Show = Bleach,
                Naming = new NamingSettings(),
                Part = part,
                Numbering = numbering,
            },
            (season, _) => Task.FromResult(season == 2 ? BloodWar : FirstSeason));

    private static readonly ShowPart Separation = new(2, 14, "BLEACH: Thousand-Year Blood War - The Separation", "AniList");

    [Theory]
    [InlineData("[SubsPlease] Bleach - Sennen Kessen-hen - Ketsubetsu-tan - 05 (1080p).mkv")]
    [InlineData("Bleach Sennen Kessen-hen Ketsubetsu-tan S01E05 1080p.mkv")]
    public async Task A_parts_episode_numbers_count_from_its_first_episode_on_TMDB(string fileName)
    {
        var plan = await Plan(fileName, Separation);

        Assert.Equal(new EpisodeAssignment(2, [18]), plan.Episode);
        Assert.Equal(RenameStatus.Check, plan.Status);
        Assert.Equal("Episode 5 of AniList's \"BLEACH: Thousand-Year Blood War - The Separation\" is S02E18 on TMDB. Check it.", plan.Message);
        Assert.Contains("S02E18", plan.NewName, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Kept_absolute_a_parts_episode_is_counted_over_the_whole_show()
    {
        var plan = await Plan("[SubsPlease] Bleach - Sennen Kessen-hen - Ketsubetsu-tan - 05 (1080p).mkv", Separation, ShowNumbering.KeepAbsolute);

        Assert.Contains("384", plan.NewName, StringComparison.Ordinal); // 366 + 18.
    }

    [Fact]
    public async Task Numbers_in_the_parts_own_season_are_left_as_they_are()
    {
        var plan = await Plan("Bleach S02E20.mkv", Separation);

        Assert.Equal(new EpisodeAssignment(2, [20]), plan.Episode);
        Assert.Equal(RenameStatus.Ready, plan.Status);
    }
}
