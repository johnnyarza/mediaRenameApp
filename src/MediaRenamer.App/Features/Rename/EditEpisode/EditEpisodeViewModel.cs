using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using MediaRenamer.App.Shared;
using MediaRenamer.Core.Metadata;
using MediaRenamer.Core.Naming;
using MediaRenamer.Core.Planning;
using MediaRenamer.Core.Settings;

namespace MediaRenamer.App.Features.Rename.EditEpisode;

/// <summary>The Edit episode dialog: pick the season and episode of a file by hand, mark it a special, or skip it.</summary>
public sealed partial class EditEpisodeViewModel : ObservableObject
{
    private readonly ShowDetails _show;
    private readonly RenameRow _row;
    private readonly Func<int, CancellationToken, Task<SeasonDetails>> _getSeason;
    private readonly NamingSettings _naming;
    private readonly CancellationTokenSource _closing = new();
    private int? _wantedEpisode;
    private int _loadVersion;

    public EditEpisodeViewModel(ShowDetails show, RenameRow row, Func<int, CancellationToken, Task<SeasonDetails>> getSeason, NamingSettings naming)
    {
        _show = show;
        _row = row;
        _getSeason = getSeason;
        _naming = naming;

        Seasons = [.. show.Seasons.Where(s => s.Number > 0).Select(s => new Choice<int>(s.Number, $"Season {s.Number} ({s.EpisodeCount} episodes)"))];
        HasSpecials = show.Seasons.Any(s => s.Number == 0 && s.EpisodeCount > 0);

        var current = row.Manual ?? row.Plan?.Episode;
        ReadAs = row.IsSkipped
            ? "You marked this file as not an episode."
            : current is null ? "No episode was found from the name." : $"Now: {current}";

        _mode = row.IsSkipped ? EditEpisodeMode.Skip : current?.Season == 0 && HasSpecials ? EditEpisodeMode.Special : EditEpisodeMode.Episode;
        _selectedSeason = current is { Season: > 0 } ? current.Season : Seasons.FirstOrDefault()?.Value ?? 1;
        _isTwoEpisodes = current?.Episodes.Count > 1;
        _wantedEpisode = current?.Episodes[0];
        _ = LoadEpisodesAsync();
    }

    public string FileName => _row.Item.Name;

    public string ShowName => _show.Year is { } year ? $"{_show.Name} ({year})" : _show.Name;

    public string ReadAs { get; }

    public IReadOnlyList<Choice<int>> Seasons { get; }

    public bool HasSpecials { get; }

    public ObservableCollection<EpisodeInfo> Episodes { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEpisodePickerVisible), nameof(IsSeasonPickerVisible), nameof(CanSave))]
    private EditEpisodeMode _mode;

    [ObservableProperty]
    private int _selectedSeason;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSave))]
    private EpisodeInfo? _selectedEpisode;

    [ObservableProperty]
    private bool _isTwoEpisodes;

    [ObservableProperty]
    private bool _isLoading;

    [ObservableProperty]
    private string? _loadError;

    [ObservableProperty]
    private string _newNamePreview = string.Empty;

    public bool IsEpisodePickerVisible => Mode != EditEpisodeMode.Skip;

    public bool IsSeasonPickerVisible => Mode == EditEpisodeMode.Episode;

    public bool CanSave => Mode == EditEpisodeMode.Skip || SelectedEpisode is not null;

    partial void OnModeChanged(EditEpisodeMode value)
    {
        _wantedEpisode = null;
        _ = LoadEpisodesAsync();
    }

    partial void OnSelectedSeasonChanged(int value)
    {
        _wantedEpisode = null;
        _ = LoadEpisodesAsync();
    }

    partial void OnSelectedEpisodeChanged(EpisodeInfo? value) => UpdatePreview();

    partial void OnIsTwoEpisodesChanged(bool value) => UpdatePreview();

    /// <summary>The choice to apply when the user presses Save.</summary>
    public EditEpisodeResult GetResult()
    {
        if (Mode == EditEpisodeMode.Skip || SelectedEpisode is null)
        {
            return new EditEpisodeResult(null, Skip: true);
        }

        return new EditEpisodeResult(new EpisodeAssignment(SelectedEpisode.Season, ChosenEpisodes().Select(e => e.Number).ToList()), Skip: false);
    }

    /// <summary>Stops loading when the dialog closes.</summary>
    public void Close() => _closing.Cancel();

    private async Task LoadEpisodesAsync()
    {
        if (Mode == EditEpisodeMode.Skip)
        {
            NewNamePreview = "Not renamed";
            return;
        }

        var season = Mode == EditEpisodeMode.Special ? 0 : SelectedSeason;
        var version = ++_loadVersion;
        IsLoading = true;
        LoadError = null;
        try
        {
            var details = await _getSeason(season, _closing.Token);
            if (version != _loadVersion)
            {
                return;
            }

            Episodes.Clear();
            foreach (var episode in details.Episodes)
            {
                Episodes.Add(episode);
            }

            SelectedEpisode = Episodes.FirstOrDefault(e => e.Number == _wantedEpisode) ?? Episodes.FirstOrDefault();
        }
        catch (MetadataException ex)
        {
            LoadError = ex.Message;
        }
        catch (OperationCanceledException)
        {
            // Dialog closed.
        }
        finally
        {
            if (version == _loadVersion)
            {
                IsLoading = false;
            }
        }

        UpdatePreview();
    }

    private List<EpisodeInfo> ChosenEpisodes()
    {
        if (SelectedEpisode is null)
        {
            return [];
        }

        var chosen = new List<EpisodeInfo> { SelectedEpisode };
        if (IsTwoEpisodes && Episodes.FirstOrDefault(e => e.Number == SelectedEpisode.Number + 1) is { } next)
        {
            chosen.Add(next);
        }

        return chosen;
    }

    private void UpdatePreview()
    {
        var episodes = ChosenEpisodes();
        if (Mode == EditEpisodeMode.Skip)
        {
            NewNamePreview = "Not renamed";
            return;
        }

        if (episodes.Count == 0)
        {
            NewNamePreview = "Pick an episode";
            return;
        }

        var values = new TemplateValues
        {
            Show = _show.Name,
            Year = _show.Year,
            Season = episodes[0].Season,
            Episodes = [.. episodes.Select(e => e.Number)],
            Absolute = Core.Matching.AbsoluteEpisodes.ToAbsolute(episodes[0].Season, episodes[0].Number, _show.Seasons),
            Title = MediaNamer.EpisodeTitle(episodes),
            Resolution = _row.Item.Parsed.Resolution,
        };
        NewNamePreview = MediaNamer.EpisodeFile(_naming, values, _row.Item.Parsed.Extension);
    }
}
