using MediaRenamer.Core.Metadata;
using MediaRenamer.Core.Naming;
using MediaRenamer.Core.Settings;

namespace MediaRenamer.Core.Tests.Naming;

public class MediaNamerTests
{
    private static readonly NamingSettings Jellyfin = new();

    [Fact]
    public void Episode_folder_has_the_tmdb_tag_and_the_season()
    {
        var values = new TemplateValues { Show = "Breaking Bad", Year = 2008, Season = 1 };

        Assert.Equal(@"Breaking Bad (2008) [tmdbid-1396]\Season 01", MediaNamer.EpisodeFolder(Jellyfin, values, FolderId.Tmdb(1396)));
    }

    [Fact]
    public void Movie_folder_has_the_tmdb_tag()
    {
        var values = new TemplateValues { Title = "Dune: Part Two", Year = 2024 };

        Assert.Equal("Dune - Part Two (2024) [tmdbid-693134]", MediaNamer.MovieFolder(Jellyfin, values, 693134));
    }

    [Fact]
    public void Episode_titles_are_joined_and_repeats_dropped()
    {
        EpisodeInfo[] episodes =
        [
            new(1, 1, "Part One", null),
            new(1, 2, "Part Two", null),
            new(1, 3, "Part Two", null),
            new(1, 4, "", null),
        ];

        Assert.Equal("Part One & Part Two", MediaNamer.EpisodeTitle(episodes));
    }

    [Fact]
    public void A_show_TMDB_does_not_have_gets_its_TheTVDB_tag()
    {
        var values = new TemplateValues { Show = "Dexter: Resurrection", Year = 2025, Season = 1 };

        Assert.Equal(@"Dexter - Resurrection (2025) [tvdbid-452595]\Season 01", MediaNamer.EpisodeFolder(Jellyfin, values, FolderId.Tvdb(452595)));
    }
}
