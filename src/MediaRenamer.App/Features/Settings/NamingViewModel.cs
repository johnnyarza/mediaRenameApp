using CommunityToolkit.Mvvm.ComponentModel;
using MediaRenamer.App.Shared;
using MediaRenamer.Core.Naming;
using MediaRenamer.Core.Settings;

namespace MediaRenamer.App.Features.Settings;

/// <summary>
/// The "File and folder names" card: preset, templates and a live preview.
/// Valid changes are saved at once; an invalid template shows its error and is not saved.
/// </summary>
public sealed partial class NamingViewModel : ObservableObject
{
    private readonly SettingsService _settings;

    /// <summary>True while fields are filled from code, so the change handlers don't save or re-detect the preset.</summary>
    private bool _isLoading;

    public NamingViewModel(SettingsService settings)
    {
        _settings = settings;
        Load(settings.Current.Naming);
    }

    public IReadOnlyList<Choice<NamingPreset>> Presets { get; } =
    [
        new(NamingPreset.Jellyfin, "Jellyfin (recommended)"),
        new(NamingPreset.Plex, "Plex"),
        new(NamingPreset.Kodi, "Kodi"),
        new(NamingPreset.Custom, "Custom"),
    ];

    public IReadOnlyList<Choice<MultiEpisodeStyle>> MultiEpisodeStyles { get; } =
    [
        new(MultiEpisodeStyle.Range, "S01E01-E02"),
        new(MultiEpisodeStyle.Chain, "S01E01E02"),
    ];

    /// <summary>The "Insert" chips under the templates.</summary>
    public IReadOnlyList<string> TokenChips { get; } = TemplateTokens.EpisodeChips;

    /// <summary>The "Insert" chips under the music templates.</summary>
    public IReadOnlyList<string> TrackTokenChips { get; } = TemplateTokens.TrackChips;

    [ObservableProperty]
    private NamingPreset _preset;

    [ObservableProperty]
    private string _episodeTemplate = string.Empty;

    [ObservableProperty]
    private string _showFolderTemplate = string.Empty;

    [ObservableProperty]
    private string _seasonFolderTemplate = string.Empty;

    [ObservableProperty]
    private string _movieTemplate = string.Empty;

    [ObservableProperty]
    private string _trackTemplate = string.Empty;

    [ObservableProperty]
    private string _artistFolderTemplate = string.Empty;

    [ObservableProperty]
    private string _albumFolderTemplate = string.Empty;

    [ObservableProperty]
    private string? _trackError;

    [ObservableProperty]
    private string? _artistFolderError;

    [ObservableProperty]
    private string? _albumFolderError;

    [ObservableProperty]
    private string _trackPreview = string.Empty;

    [ObservableProperty]
    private string _discTrackPreview = string.Empty;

    [ObservableProperty]
    private MultiEpisodeStyle _multiEpisodeStyle;

    [ObservableProperty]
    private string _colonReplacement = string.Empty;

    [ObservableProperty]
    private string? _episodeError;

    [ObservableProperty]
    private string? _showFolderError;

    [ObservableProperty]
    private string? _seasonFolderError;

    [ObservableProperty]
    private string? _movieError;

    [ObservableProperty]
    private string _episodePreview = string.Empty;

    [ObservableProperty]
    private string _twoEpisodePreview = string.Empty;

    [ObservableProperty]
    private string _moviePreview = string.Empty;

    partial void OnPresetChanged(NamingPreset value)
    {
        if (_isLoading || value == NamingPreset.Custom)
        {
            return;
        }

        // Choosing a preset replaces the templates with the preset's.
        Load(NamingPresets.Apply(Current(), value));
        Save();
    }

    partial void OnEpisodeTemplateChanged(string value) => TemplatesEdited();

    partial void OnShowFolderTemplateChanged(string value) => TemplatesEdited();

    partial void OnSeasonFolderTemplateChanged(string value) => TemplatesEdited();

    partial void OnMovieTemplateChanged(string value) => TemplatesEdited();

    // Music templates aren't part of the presets: Jellyfin, Plex and Kodi read the tags of music files.
    partial void OnTrackTemplateChanged(string value) => SaveUnlessLoading();

    partial void OnArtistFolderTemplateChanged(string value) => SaveUnlessLoading();

    partial void OnAlbumFolderTemplateChanged(string value) => SaveUnlessLoading();

    partial void OnMultiEpisodeStyleChanged(MultiEpisodeStyle value) => SaveUnlessLoading();

    partial void OnColonReplacementChanged(string value) => SaveUnlessLoading();

    /// <summary>A typed template: the preset becomes Custom unless the templates still match one exactly.</summary>
    private void TemplatesEdited()
    {
        if (_isLoading)
        {
            return;
        }

        _isLoading = true;
        Preset = NamingPresets.Detect(NamingPresets.TemplatesOf(Current()));
        _isLoading = false;

        Save();
    }

    private void SaveUnlessLoading()
    {
        if (!_isLoading)
        {
            Save();
        }
    }

    private void Save()
    {
        var naming = Current();

        EpisodeError = NameTemplate.Validate(naming.EpisodeTemplate, TemplateKind.Episode);
        ShowFolderError = NameTemplate.Validate(naming.ShowFolderTemplate, TemplateKind.ShowFolder);
        SeasonFolderError = NameTemplate.Validate(naming.SeasonFolderTemplate, TemplateKind.SeasonFolder);
        MovieError = NameTemplate.Validate(naming.MovieTemplate, TemplateKind.Movie);
        TrackError = NameTemplate.Validate(naming.TrackTemplate, TemplateKind.Track);
        ArtistFolderError = NameTemplate.Validate(naming.ArtistFolderTemplate, TemplateKind.ArtistFolder);
        AlbumFolderError = NameTemplate.Validate(naming.AlbumFolderTemplate, TemplateKind.AlbumFolder);

        if (EpisodeError is null && ShowFolderError is null && SeasonFolderError is null && MovieError is null
            && TrackError is null && ArtistFolderError is null && AlbumFolderError is null)
        {
            _settings.Update(s => s with { Naming = naming });
            UpdatePreview(naming);
        }
    }

    private void Load(NamingSettings naming)
    {
        _isLoading = true;
        Preset = naming.Preset;
        EpisodeTemplate = naming.EpisodeTemplate;
        ShowFolderTemplate = naming.ShowFolderTemplate;
        SeasonFolderTemplate = naming.SeasonFolderTemplate;
        MovieTemplate = naming.MovieTemplate;
        TrackTemplate = naming.TrackTemplate;
        ArtistFolderTemplate = naming.ArtistFolderTemplate;
        AlbumFolderTemplate = naming.AlbumFolderTemplate;
        MultiEpisodeStyle = naming.MultiEpisodeStyle;
        ColonReplacement = naming.ColonReplacement;
        _isLoading = false;

        EpisodeError = ShowFolderError = SeasonFolderError = MovieError = TrackError = ArtistFolderError = AlbumFolderError = null;
        UpdatePreview(naming);
    }

    private void UpdatePreview(NamingSettings naming)
    {
        EpisodePreview = NamingPreview.Episode(naming);
        TwoEpisodePreview = NamingPreview.TwoEpisodes(naming);
        MoviePreview = NamingPreview.Movie(naming);
        TrackPreview = NamingPreview.Track(naming);
        DiscTrackPreview = NamingPreview.DiscTrack(naming);
    }

    private NamingSettings Current() => new()
    {
        Preset = Preset,
        EpisodeTemplate = EpisodeTemplate,
        ShowFolderTemplate = ShowFolderTemplate,
        SeasonFolderTemplate = SeasonFolderTemplate,
        MovieTemplate = MovieTemplate,
        TrackTemplate = TrackTemplate,
        ArtistFolderTemplate = ArtistFolderTemplate,
        AlbumFolderTemplate = AlbumFolderTemplate,
        MultiEpisodeStyle = MultiEpisodeStyle,
        ColonReplacement = ColonReplacement,
    };
}
