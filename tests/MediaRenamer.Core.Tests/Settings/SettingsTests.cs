using MediaRenamer.Core.Settings;
using MediaRenamer.Core.Tests.TestHelpers;

namespace MediaRenamer.Core.Tests.Settings;

public class SettingsTests
{
    [Fact]
    public void Load_returns_defaults_when_file_is_missing()
    {
        using var temp = new TempDirectory();
        var store = new JsonSettingsStore(Path.Combine(temp.Path, "settings.json"));

        var settings = store.Load();

        Assert.Equal(new AppSettings(), settings);
        Assert.Equal(ThemePreference.Dark, settings.Theme);
    }

    [Fact]
    public void Save_then_load_round_trips_and_creates_the_folder()
    {
        using var temp = new TempDirectory();
        var store = new JsonSettingsStore(Path.Combine(temp.Path, "sub", "settings.json"));
        var saved = new AppSettings { Theme = ThemePreference.Light, IncludeSubfolders = false };

        store.Save(saved);

        Assert.Equal(saved, store.Load());
    }

    [Fact]
    public void Enums_are_saved_as_names()
    {
        using var temp = new TempDirectory();
        var path = Path.Combine(temp.Path, "settings.json");

        new JsonSettingsStore(path).Save(new AppSettings { Theme = ThemePreference.System });

        Assert.Contains("\"System\"", File.ReadAllText(path));
    }

    [Fact]
    public void Corrupt_file_gives_defaults_and_is_backed_up()
    {
        using var temp = new TempDirectory();
        var path = temp.CreateFile("settings.json", "{ this is not json");

        var settings = new JsonSettingsStore(path).Load();

        Assert.Equal(new AppSettings(), settings);
        Assert.True(File.Exists(path + ".corrupt.bak"));
    }

    [Fact]
    public void Missing_properties_keep_their_defaults()
    {
        using var temp = new TempDirectory();
        var path = temp.CreateFile("settings.json", "{ \"Theme\": \"Light\" }");

        var settings = new JsonSettingsStore(path).Load();

        Assert.Equal(ThemePreference.Light, settings.Theme);
        Assert.True(settings.IncludeSubfolders);
    }

    [Fact]
    public void A_tracker_section_saved_before_the_reminder_existed_keeps_reminding()
    {
        using var temp = new TempDirectory();
        var path = temp.CreateFile("settings.json", "{ \"Tracker\": { \"Address\": null, \"AccessKeyProtected\": null } }");

        var settings = new JsonSettingsStore(path).Load();

        Assert.True(settings.Tracker.RemindWhenNotSetUp);
    }

    [Fact]
    public void A_settings_file_from_an_older_version_gets_the_new_sections_with_defaults()
    {
        using var temp = new TempDirectory();
        var path = temp.CreateFile("settings.json", "{ \"Theme\": \"Dark\", \"IncludeSubfolders\": false, \"TmdbKeyProtected\": \"abc\" }");

        var settings = new JsonSettingsStore(path).Load();

        Assert.False(settings.HasCompletedSetup);
        Assert.Equal("abc", settings.TmdbKeyProtected);
        Assert.Equal(new NamingSettings(), settings.Naming);
        Assert.Equal(new LibrarySettings(), settings.Library);
        Assert.Equal(AfterRenameAction.Ask, settings.Library.AfterRename);
    }

    [Fact]
    public void Nested_sections_round_trip()
    {
        using var temp = new TempDirectory();
        var store = new JsonSettingsStore(Path.Combine(temp.Path, "settings.json"));
        var settings = new AppSettings
        {
            HasCompletedSetup = true,
            Naming = new NamingSettings { Preset = NamingPreset.Custom, EpisodeTemplate = "{Show} E{Episode}", MultiEpisodeStyle = MultiEpisodeStyle.Chain },
            Anime = new AnimeSettings { AbsoluteNumbering = AbsoluteNumberingMode.KeepAbsolute },
            Files = new FileSettings { VideoExtensions = ".mkv" },
            Library = new LibrarySettings { AfterRename = AfterRenameAction.NeverMove, TvFolder = @"\\server\Media\TvShows" },
            Watch = new WatchSettings { Enabled = true, AutoRename = true, Folders = [@"\\server\Torrents"] },
        };

        store.Save(settings);

        Assert.Equal(settings, store.Load());
    }

    [Fact]
    public void Watch_settings_differ_by_auto_rename()
    {
        var off = new WatchSettings { Enabled = true, Folders = [@"D:\Downloads"] };

        Assert.NotEqual(off, off with { AutoRename = true });
        Assert.Equal(off, off with { Folders = [@"D:\Downloads"] });
    }

    [Fact]
    public void SettingsService_saves_changes_and_raises_Changed()
    {
        using var temp = new TempDirectory();
        var store = new JsonSettingsStore(Path.Combine(temp.Path, "settings.json"));
        var service = new SettingsService(store);
        AppSettings? raised = null;
        service.Changed += (_, s) => raised = s;

        service.Update(s => s with { Theme = ThemePreference.Light });

        Assert.Equal(ThemePreference.Light, service.Current.Theme);
        Assert.Equal(ThemePreference.Light, raised?.Theme);
        Assert.Equal(ThemePreference.Light, store.Load().Theme);
    }

    [Fact]
    public void SettingsService_does_nothing_when_value_is_unchanged()
    {
        using var temp = new TempDirectory();
        var path = Path.Combine(temp.Path, "settings.json");
        var service = new SettingsService(new JsonSettingsStore(path));
        var raised = false;
        service.Changed += (_, _) => raised = true;

        service.Update(s => s with { Theme = s.Theme });

        Assert.False(raised);
        Assert.False(File.Exists(path));
    }
}
