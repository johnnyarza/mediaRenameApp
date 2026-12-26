using System.IO;
using System.Security.Cryptography;
using MediaRenamer.Core;
using MediaRenamer.Core.Matching;
using MediaRenamer.Core.Metadata;
using MediaRenamer.Core.Music;
using MediaRenamer.Core.Naming;
using MediaRenamer.Core.Planning;
using MediaRenamer.Core.Settings;

namespace MediaRenamer.App.Features.Rename;

/// <summary>
/// Matches groups of files to TMDB and works out each file's new name. Season lists are kept in memory
/// for the batch, so changing a template or an episode doesn't download them again.
/// </summary>
public sealed class RenameMatcher
{
    private readonly IMetadataProvider _provider;
    private readonly MatchMemory _memory;
    private readonly SettingsService _settings;
    private readonly OtherSourceMatcher _otherSources;
    private readonly IReadOnlyList<IEpisodeSource> _episodeSources;
    private readonly IMusicTagReader _tags;
    private readonly IAlbumSource _albums;
    private readonly Dictionary<(string Source, int ShowId, int Season), Task<SeasonDetails>> _seasons = [];
    private readonly Dictionary<int, Task<IReadOnlyList<EpisodeGroup>>> _orders = [];

    public RenameMatcher(
        IMetadataProvider provider,
        MatchMemory memory,
        SettingsService settings,
        OtherSourceMatcher otherSources,
        IEnumerable<IEpisodeSource> episodeSources,
        IMusicTagReader tags,
        IAlbumSource albums)
    {
        _tags = tags;
        _albums = albums;
        _provider = provider;
        _otherSources = otherSources;
        _episodeSources = [.. episodeSources];
        _memory = memory;
        _settings = settings;
    }

    /// <summary>Forgets the loaded seasons, for a new batch.</summary>
    public void ClearCache()
    {
        _seasons.Clear();
        _orders.Clear();
    }

    /// <summary>Finds the show or movie for a group: a remembered choice first, then a TMDB search.</summary>
    public async Task AutoMatchAsync(RenameGroup group, CancellationToken cancellationToken)
    {
        group.State = GroupState.Matching;
        group.StateMessage = null;
        if (group.IsAlbum)
        {
            await MatchAlbumAsync(group, cancellationToken);
            return;
        }

        try
        {
            if (group.SearchTitle.Length == 0)
            {
                NotMatched(group, "No show name in the file names. Use Find the show to pick one.");
                return;
            }

            // A remembered choice wins, even for names that don't look like a show or a movie.
            if (_memory.Find(group.SearchTitle) is { } remembered)
            {
                await UseRememberedAsync(group, remembered, cancellationToken);
                return;
            }

            if (group.Kind == GroupKind.Unknown)
            {
                NotMatched(group, "These names have no episode number or year. Use Find the show to pick one.");
                return;
            }

            if (group.Kind == GroupKind.Show)
            {
                var results = await _provider.SearchShowsAsync(group.SearchTitle, group.SearchYear, cancellationToken);
                var pick = MatchPicker.Pick(group.SearchTitle, group.SearchYear, [.. results.Select(r => new MatchCandidate(r.Id, r.Name, r.Year, r.OriginalName))]);
                if (pick is not { IsSure: true }
                    && await FindElsewhereAsync(() => _otherSources.FindShowAsync(
                        group.SearchTitle, group.SearchYear, group.HasAbsoluteNumbers, outsideTmdb: pick is null, cancellationToken)) is { } found)
                {
                    if (found.OnTmdb)
                    {
                        await UseShowAsync(group, found.Match.Id, MatchHow.Found, cancellationToken, found.Source, found.Part);
                    }
                    else
                    {
                        await UseOtherShowAsync(group, found.Source!, found.Match.Id, cancellationToken);
                    }

                    return;
                }

                if (pick is null)
                {
                    NotMatched(group, $"TMDB has no show called \"{group.SearchTitle}\". Use Find the show to search for it.");
                    return;
                }

                await UseShowAsync(group, pick.Candidate.Id, pick.IsSure ? MatchHow.Automatic : MatchHow.Guess, cancellationToken);
            }
            else
            {
                var results = await _provider.SearchMoviesAsync(group.SearchTitle, group.SearchYear, cancellationToken);
                var pick = MatchPicker.Pick(group.SearchTitle, group.SearchYear, [.. results.Select(r => new MatchCandidate(r.Id, r.Title, r.Year, r.OriginalTitle))]);
                if (pick is not { IsSure: true }
                    && await FindElsewhereAsync(() => _otherSources.FindMovieAsync(group.SearchTitle, group.SearchYear, cancellationToken)) is { } found)
                {
                    UseMovie(group, found.Match, MatchHow.Found, found.Source);
                    return;
                }

                if (pick is null)
                {
                    NotMatched(group, $"TMDB has no movie called \"{group.SearchTitle}\". Use Find the show to search for it.");
                    return;
                }

                UseMovie(group, results.First(r => r.Id == pick.Candidate.Id), pick.IsSure ? MatchHow.Automatic : MatchHow.Guess);
            }
        }
        catch (MetadataException ex)
        {
            Fail(group, ex.Message);
        }
    }

    /// <summary>A lookup failed: the group has no match (not even an earlier one) and says why; Retry tries again.</summary>
    public static void Fail(RenameGroup group, string message)
    {
        group.Show = null;
        group.Part = null;
        group.Movie = null;
        group.IsGuess = false;
        group.MatchNote = null;
        group.StateMessage = message;
        group.State = GroupState.Failed;
    }

    /// <summary>
    /// An album with complete tags is named from them. Otherwise it is looked up on MusicBrainz: by the release id Picard
    /// leaves in the tags; a song on its own ("Artist - Title", no album tag) by its title and artist; else by the album
    /// and artist from the tags or the folder name. When MusicBrainz has nothing, tags that name the album are still used.
    /// </summary>
    private async Task MatchAlbumAsync(RenameGroup group, CancellationToken cancellationToken)
    {
        var files = group.Rows.Select(r => (r.Item.FullPath, Tags: r.Item.Music ?? MusicTags.Empty)).ToList();
        var (album, problem) = MusicPlanner.AlbumFromTags([.. files.Select(f => f.Tags)]);
        // Tags that give every file a title and a track are enough, unless two files claim the same track: one of them is
        // tagged wrongly, and the album's track list (with the songs' lengths) sorts them out.
        if (album is not null && files.All(f => f.Tags is { Title: not null, Track: not null })
            && !AlbumMatcher.TracksClaimedTwice([.. files.Select(f => f.Tags)]))
        {
            await UseTagsAsync(group, album, "Named from the files' tags", cancellationToken);
            return;
        }

        try
        {
            var releaseId = files.Select(f => f.Tags.MusicBrainzReleaseId).OfType<string>()
                .GroupBy(id => id).OrderByDescending(g => g.Count()).Select(g => g.Key).FirstOrDefault();
            if (releaseId is not null)
            {
                await UseReleaseAsync(group, releaseId, "Found on MusicBrainz by the id in the tags", isSure: true, cancellationToken);
                return;
            }

            if (files.Count == 1 && AlbumMatcher.SongQueryFor(files[0]) is { } song)
            {
                var albums = await _albums.SearchTracksAsync(
                    AlbumMatcher.MainArtist(song.Artist), AlbumMatcher.WithoutFeaturing(song.Title), cancellationToken);
                if (AlbumMatcher.PickTrack(albums, song.Artist, song.Title) is { } hit)
                {
                    var note = hit.IsSure ? "Found on MusicBrainz by the song's title and artist" : "Best guess on MusicBrainz by the song's title. Check it.";
                    await UseReleaseAsync(group, hit.Listing.Id, note, hit.IsSure, cancellationToken, hit.Listing.Track);
                    return;
                }

                group.Album = null;
                NotMatched(group, $"MusicBrainz has no song called \"{song.Title}\" by {song.Artist}. Use Find the album to search by song or album.");
                return;
            }

            if (AlbumMatcher.QueryFor(files) is not { } query)
            {
                group.Album = null;
                NotMatched(group, $"{problem} The folder name doesn't say the album either. Use Find the album.");
                return;
            }

            var listings = await _albums.SearchAsync(query.Artist, query.Album, cancellationToken);
            if (AlbumMatcher.Pick(listings, files.Count, query.Album) is { } pick)
            {
                await UseReleaseAsync(
                    group, pick.Listing.Id, pick.IsSure ? "Found on MusicBrainz" : "Best guess on MusicBrainz. Check it.", pick.IsSure, cancellationToken);
            }
            else if (album is not null)
            {
                await UseTagsAsync(group, album, "Named from the files' tags; MusicBrainz didn't know the album", cancellationToken);
            }
            else
            {
                group.Album = null;
                var by = query.Artist is null ? string.Empty : $" by {query.Artist}";
                NotMatched(group, $"MusicBrainz has no album called \"{query.Album}\"{by}. Use Find the album.");
            }
        }
        catch (MetadataException ex) when (album is not null)
        {
            await UseTagsAsync(group, album, $"Named from the files' tags ({ex.Message})", cancellationToken);
        }
        catch (MetadataException ex)
        {
            group.Album = null;
            group.Release = null;
            group.SongTrack = null;
            Fail(group, ex.Message);
        }
    }

    /// <summary>Uses the album the user picked in Find the album.</summary>
    public Task UseAlbumAsync(RenameGroup group, AlbumListing listing, CancellationToken cancellationToken)
    {
        group.State = GroupState.Matching;
        return UseReleaseAsync(group, listing.Id, "Chosen by you on MusicBrainz", isSure: true, cancellationToken, listing.Track);
    }

    private async Task UseTagsAsync(RenameGroup group, AlbumInfo album, string note, CancellationToken cancellationToken)
    {
        var cover = await Task.Run(() => CoverOf([.. group.Rows.Select(r => r.Item)]), cancellationToken);
        group.Release = null;
        group.SongTrack = null;
        group.Album = album with { CoverUrl = cover };
        AlbumMatched(group, note, isSure: true);
    }

    /// <param name="song">For a song found by its title: its track on the album, which the file gets.</param>
    private async Task UseReleaseAsync(
        RenameGroup group, string releaseId, string note, bool isSure, CancellationToken cancellationToken, ReleaseTrack? song = null)
    {
        var release = await _albums.GetAsync(releaseId, cancellationToken);

        // A cover in the files or the folder is surely there; the Cover Art Archive may have none.
        var cover = await Task.Run(() => CoverOf([.. group.Rows.Select(r => r.Item)]), cancellationToken);
        group.Release = release;
        group.SongTrack = song is null ? null : release.Tracks.FirstOrDefault(t => t.Disc == song.Disc && t.Number == song.Number) ?? song;
        group.Album = AlbumMatcher.AlbumOf(release, _albums.Name) with { CoverUrl = cover ?? release.CoverUrl };
        AlbumMatched(group, note, isSure);
    }

    private static void AlbumMatched(RenameGroup group, string note, bool isSure)
    {
        group.IsGuess = !isSure;
        group.MatchNote = note;
        group.StateMessage = null;
        group.State = GroupState.Matched;
    }

    /// <summary>The first picture in the tracks' tags (saved to the cache, to show it), else the album's cover.jpg.</summary>
    private Uri? CoverOf(IReadOnlyList<FileItem> files)
    {
        foreach (var file in files.Where(f => f.Music?.HasCover == true).Take(3))
        {
            if (_tags.ReadCover(file.FullPath) is not { } cover)
            {
                continue;
            }

            try
            {
                var folder = Path.Combine(AppPaths.CacheDirectory, "covers");
                Directory.CreateDirectory(folder);
                var path = Path.Combine(folder, Convert.ToHexString(SHA256.HashData(cover.Data))[..32] + cover.Extension);
                if (!File.Exists(path))
                {
                    File.WriteAllBytes(path, cover.Data);
                }

                return new Uri(path);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                break;
            }
        }

        return files.Select(f => AlbumGrouping.AlbumFolder(f.FullPath)).Distinct(StringComparer.OrdinalIgnoreCase)
            .SelectMany(AlbumArt.In)
            .Select(p => new Uri(p))
            .FirstOrDefault();
    }

    /// <summary>Uses the show the user picked (or that was found) and loads its season list.</summary>
    /// <param name="foundThrough">For <see cref="MatchHow.Found"/>: the source that led to the show; null for another spelling on TMDB.</param>
    /// <param name="part">The files are this part of the show (an AniList sequel); null for the whole show.</param>
    public async Task UseShowAsync(
        RenameGroup group, int showId, MatchHow how, CancellationToken cancellationToken, string? foundThrough = null, ShowPart? part = null)
    {
        group.State = GroupState.Matching;
        UseLoadedShow(group, await _provider.GetShowAsync(showId, cancellationToken), how, foundThrough, part);
    }

    /// <summary>Uses a show TMDB doesn't have, named from the source's episode list (TVmaze).</summary>
    public async Task UseOtherShowAsync(RenameGroup group, string source, int showId, CancellationToken cancellationToken, MatchHow how = MatchHow.Found)
    {
        group.State = GroupState.Matching;
        UseLoadedShow(group, await EpisodeSource(source).GetShowAsync(showId, cancellationToken), how, source);
    }

    /// <summary>
    /// A show or movie picked in Find the show from TVmaze or AniList: it is looked up on TMDB by its ids and names. A TVmaze
    /// show TMDB doesn't have is named from TVmaze; otherwise a pick TMDB doesn't have fails with a message.
    /// </summary>
    public async Task UseListingAsync(RenameGroup group, string source, OtherListing listing, Core.Matching.MatchKind kind, CancellationToken cancellationToken)
    {
        group.State = GroupState.Matching;
        var from = _otherSources.Sources.First(s => s.Name == source);
        if (kind == Core.Matching.MatchKind.Show)
        {
            var found = await _otherSources.ResolveShowAsync(from, listing, cancellationToken)
                ?? throw new MetadataException(MetadataErrorKind.NotFound,
                    $"TMDB has no show called \"{listing.Titles[0]}\" or by its other names on {source}. Search TMDB for its English or original title.");
            if (found.OnTmdb)
            {
                await UseShowAsync(group, found.Match.Id, MatchHow.Chosen, cancellationToken, source, found.Part);
            }
            else
            {
                await UseOtherShowAsync(group, source, found.Match.Id, cancellationToken, MatchHow.Chosen);
            }

            return;
        }

        var movie = await _otherSources.ResolveMovieAsync(from, listing, cancellationToken)
            ?? throw new MetadataException(MetadataErrorKind.NotFound,
                $"TMDB has no movie called \"{listing.Titles[0]}\" or by its other names on {source}. Search TMDB for its English or original title.");
        UseMovie(group, movie.Match, MatchHow.Chosen, source);
    }

    private void UseLoadedShow(RenameGroup group, ShowDetails show, MatchHow how, string? foundThrough, ShowPart? part = null)
    {
        group.Movie = null;
        group.Part = part;
        group.Show = show;
        if (group.HasAbsoluteNumbers)
        {
            group.Numbering = _settings.Current.Anime.AbsoluteNumbering switch
            {
                AbsoluteNumberingMode.KeepAbsolute => ShowNumbering.KeepAbsolute,
                AbsoluteNumberingMode.AskPerShow => ShowNumbering.NotChosen,
                _ => ShowNumbering.ConvertToSeason,
            };
        }

        Matched(group, how, foundThrough);
    }

    public void UseMovie(RenameGroup group, MovieSummary movie, MatchHow how, string? foundThrough = null)
    {
        group.Show = null;
        group.Part = null;
        group.Movie = movie;
        Matched(group, how, foundThrough);
    }

    /// <summary>Saves the user's choice so files with this title are matched to it next time.</summary>
    public void Remember(RenameGroup group)
    {
        if (group.Show is { IsOnTmdb: false } || group.Part is not null)
        {
            // The memory holds TMDB ids, not parts of a show; a show from another source, or a part of one, is found
            // again the same way next time.
            return;
        }

        if (group.Show is { } show)
        {
            _memory.Remember(group.SearchTitle, new RememberedMatch(Core.Matching.MatchKind.Show, show.Id));
        }
        else if (group.Movie is { } movie)
        {
            _memory.Remember(group.SearchTitle, new RememberedMatch(Core.Matching.MatchKind.Movie, movie.Id));
        }
    }

    /// <summary>Works out the new name of every file in the group. Conflicts across groups are checked afterwards.</summary>
    public async Task PlanAsync(RenameGroup group, CancellationToken cancellationToken)
    {
        var naming = _settings.Current.Naming;
        if (group.Release is { } release)
        {
            // Files added to the album later are lined up with its tracks too.
            var files = group.Rows.Select(r => (r.Item.FullPath, Tags: r.Item.Music ?? MusicTags.Empty)).ToList();
            var tracks = AlbumMatcher.AssignTracks(release, files);
            if (group.SongTrack is { } song && files.Count == 1)
            {
                // A song found by its title is the track the search said (an album may have it twice, solo and with a guest).
                tracks = [new TrackMatch(song, IsSure: true)];
            }

            for (var i = 0; i < group.Rows.Count; i++)
            {
                group.Rows[i].AlbumTrack = tracks[i].Track is { } track ? AlbumMatcher.TagsFor(files[i].Tags, track, release) : null;
                group.Rows[i].AlbumTrackIsSure = tracks[i].IsSure;
            }
        }

        foreach (var row in group.Rows)
        {
            cancellationToken.ThrowIfCancellationRequested();
            row.ApplyPlan(await PlanRowAsync(group, row, naming, cancellationToken));
        }

        group.LibraryFolder = LibraryFolderOf(group, naming);
        group.RefreshSummary();
    }

    /// <summary>Loads one season of the group's show (once per batch).</summary>
    public Task<SeasonDetails> GetSeasonAsync(ShowDetails show, int season, CancellationToken cancellationToken)
    {
        var key = (show.Source, show.Id, season);
        if (!_seasons.TryGetValue(key, out var task) || task.IsFaulted || task.IsCanceled)
        {
            // Not tied to one caller's cancellation: the result is shared.
            task = show.IsOnTmdb
                ? _provider.GetSeasonAsync(show.Id, season, CancellationToken.None)
                : EpisodeSource(show.Source).GetSeasonAsync(show.Id, season, CancellationToken.None);
            _seasons[key] = task;
        }

        return task.WaitAsync(cancellationToken);
    }

    /// <summary>
    /// The other episode orders TMDB keeps for the show (TheTVDB's seasons, DVD…), best first, loaded once per batch and
    /// only when a file's season or episode isn't on TMDB as named. Empty for a show from another source, or when they
    /// can't be loaded: the file then says what TMDB lacks, as before.
    /// </summary>
    private Task<IReadOnlyList<EpisodeGroup>> GetOrdersAsync(ShowDetails show, CancellationToken cancellationToken)
    {
        if (!show.IsOnTmdb)
        {
            return Task.FromResult<IReadOnlyList<EpisodeGroup>>([]);
        }

        if (!_orders.TryGetValue(show.Id, out var task) || task.IsCanceled)
        {
            task = LoadOrdersAsync(show.Id);
            _orders[show.Id] = task;
        }

        return task.WaitAsync(cancellationToken);
    }

    private async Task<IReadOnlyList<EpisodeGroup>> LoadOrdersAsync(int showId)
    {
        try
        {
            var groups = EpisodeOrders.Ranked(await _provider.GetEpisodeGroupsAsync(showId, CancellationToken.None)).Take(6).ToList();
            return await Task.WhenAll(groups.Select(g => _provider.GetEpisodeGroupAsync(g.Id, CancellationToken.None)));
        }
        catch (MetadataException)
        {
            return [];
        }
    }

    private async Task<PlannedName> PlanRowAsync(RenameGroup group, RenameRow row, NamingSettings naming, CancellationToken cancellationToken)
    {
        if (group.IsAlbum)
        {
            row.TagChange = null;
            if (group.Album is not { } album || row.Item.Music is not { } tags)
            {
                return PlannedName.NoMatch(group.StateMessage ?? "The tags don't say which album this is.");
            }

            if (group.Release is null)
            {
                return MusicPlanner.PlanTrack(row.Item.Name, tags, album, naming, !group.IsGuess);
            }

            if (row.AlbumTrack is not { } track)
            {
                return PlannedName.NoMatch("No track of this album fits this file. Untick it, or use Find the album.");
            }

            var plan = MusicPlanner.PlanTrack(row.Item.Name, track, album, naming, !group.IsGuess,
                row.AlbumTrackIsSure ? null : "Matched to the album's track by its number or place in the folder. Check it.");
            if (_settings.Current.Music.WriteTags && plan.NewName is not null
                && TagChange.Between(tags, track with { MusicBrainzReleaseId = group.Release.Id }) is { } change)
            {
                // Jellyfin's music library reads the tags, so MusicBrainz's values go there too.
                row.TagChange = change;
                var note = $"Writes its {change.Write.Describe()} to the tags.";
                plan = plan with { Message = plan.Message is { } message ? $"{message} {note}" : note };
            }

            return plan;
        }

        switch (group.State)
        {
            case GroupState.NotMatched:
                return PlannedName.NoMatch("No show or movie matched yet. Use Find the show.");
            case GroupState.Failed:
                return PlannedName.NoMatch(group.StateMessage ?? "TMDB couldn't be reached.");
        }

        if (group.Movie is { } movie)
        {
            return NamePlanner.PlanMovie(row.Item.Name, row.Item.Parsed, movie, !group.IsGuess, naming);
        }

        if (group.Show is not { } show)
        {
            return PlannedName.NoMatch("No show or movie matched yet. Use Find the show.");
        }

        var input = new EpisodePlanInput
        {
            CurrentName = row.Item.Name,
            Parsed = row.Item.Parsed,
            Show = show,
            MatchIsSure = !group.IsGuess,
            Manual = row.Manual,
            Numbering = group.Numbering,
            Naming = naming,
            Part = group.Part,
        };

        try
        {
            return await NamePlanner.PlanEpisodeAsync(
                input, (season, ct) => GetSeasonAsync(show, season, ct), cancellationToken, ct => GetOrdersAsync(show, ct));
        }
        catch (MetadataException ex)
        {
            return PlannedName.NoMatch(ex.Message);
        }
    }

    private static string? LibraryFolderOf(RenameGroup group, NamingSettings naming)
    {
        if (group.Album is { } album)
        {
            var (artist, albumFolder) = MusicPlanner.Folders(album, naming);
            return Path.Combine(artist, albumFolder) + Path.DirectorySeparatorChar;
        }

        if (group.Show is { } show)
        {
            var season = group.Rows.Select(r => r.Plan?.Episode?.Season).FirstOrDefault(s => s is not null) ?? 1;
            var values = new TemplateValues { Show = show.Name, Year = show.Year, Season = season };
            return MediaNamer.EpisodeFolder(naming, values, show.FolderId) + Path.DirectorySeparatorChar;
        }

        if (group.Movie is { } movie)
        {
            return MediaNamer.MovieFolder(naming, new TemplateValues { Title = movie.Title, Year = movie.Year }, movie.Id) + Path.DirectorySeparatorChar;
        }

        return null;
    }

    private async Task UseRememberedAsync(RenameGroup group, RememberedMatch remembered, CancellationToken cancellationToken)
    {
        if (remembered.Kind == Core.Matching.MatchKind.Show)
        {
            await UseShowAsync(group, remembered.Id, MatchHow.Remembered, cancellationToken);
        }
        else
        {
            UseMovie(group, await _provider.GetMovieAsync(remembered.Id, cancellationToken), MatchHow.Remembered);
        }
    }

    /// <summary>
    /// Asks the other sources. Their failures (and TMDB's during this second look) leave the plain search's result,
    /// so a slow or missing source never costs a match.
    /// </summary>
    private static async Task<FoundThrough<T>?> FindElsewhereAsync<T>(Func<Task<FoundThrough<T>?>> find)
    {
        try
        {
            return await find();
        }
        catch (MetadataException)
        {
            return null;
        }
    }

    private IEpisodeSource EpisodeSource(string name) =>
        _episodeSources.FirstOrDefault(s => s.Name == name)
        ?? throw new MetadataException(MetadataErrorKind.NotFound, $"{name} can't list episodes.");

    private static void Matched(RenameGroup group, MatchHow how, string? foundThrough)
    {
        group.IsGuess = how == MatchHow.Guess;
        group.MatchNote = how switch
        {
            _ when group.Show is { IsOnTmdb: false } show =>
                $"Not on TMDB: named from {show.Source}, and the new folder is tagged {show.FolderId.Tag}. The tracker can't follow it until TMDB lists it.",
            MatchHow.Automatic => "Matched automatically",
            MatchHow.Guess => "Best guess: the name didn't match exactly. Check it.",
            MatchHow.Remembered => "Your earlier choice for this title",
            _ when group.Part is { } part => $"{(how == MatchHow.Chosen ? "Chosen by you" : "Found")} through {part.Source}: "
                + $"\"{part.Title}\" is {group.Show!.Name} season {part.Season} on TMDB, from episode {part.FirstEpisode}",
            MatchHow.Found when foundThrough is not null => $"Found through {foundThrough}",
            MatchHow.Found => "Found on TMDB with another spelling of the title",
            MatchHow.Chosen when foundThrough is not null => $"Chosen by you, found on TMDB through {foundThrough}",
            _ => "Chosen by you",
        };
        group.StateMessage = null;
        group.State = GroupState.Matched;
    }

    private static void NotMatched(RenameGroup group, string message)
    {
        group.Show = null;
        group.Part = null;
        group.Movie = null;
        group.IsGuess = false;
        group.MatchNote = null;
        group.State = GroupState.NotMatched;
        group.StateMessage = message;
    }
}
