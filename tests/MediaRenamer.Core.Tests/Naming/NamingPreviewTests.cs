using MediaRenamer.Core.Naming;
using MediaRenamer.Core.Settings;

namespace MediaRenamer.Core.Tests.Naming;

public class NamingPreviewTests
{
    [Fact]
    public void Shows_the_library_path_of_a_track_and_of_one_on_a_second_disc()
    {
        Assert.Equal(@"Radiohead\OK Computer (1997)\02 - Paranoid Android.flac", NamingPreview.Track(new NamingSettings()));
        Assert.Equal(@"Various Artists\Now That's What I Call Music! 50 (2001)\2-05 - Digital Love.mp3", NamingPreview.DiscTrack(new NamingSettings()));
    }

    [Fact]
    public void Shows_the_full_library_path_of_an_episode()
    {
        Assert.Equal(
            @"Breaking Bad (2008) [tmdbid-1396]\Season 01\Breaking Bad - S01E01 - Pilot.mkv",
            NamingPreview.Episode(new NamingSettings()));
    }

    [Fact]
    public void Shows_a_two_episode_file_in_the_chosen_style()
    {
        var chain = new NamingSettings { MultiEpisodeStyle = MultiEpisodeStyle.Chain };

        Assert.StartsWith("Friends - S01E16-E17 - ", NamingPreview.TwoEpisodes(new NamingSettings()));
        Assert.StartsWith("Friends - S01E16E17 - ", NamingPreview.TwoEpisodes(chain));
    }

    [Fact]
    public void Shows_a_movie_with_the_colon_replaced()
    {
        Assert.Equal(
            @"Mission - Impossible (1996) [tmdbid-954]\Mission - Impossible (1996).mkv",
            NamingPreview.Movie(new NamingSettings()));
    }
}
