namespace MediaRenamer.Tracker.Jellyfin;

/// <summary>
/// Finds the Jellyfin shows or movies that are one folder: by folder name first, then by TMDB id. There can be more than
/// one (an old entry Jellyfin kept after a rename, next to the new one), so all of them are returned.
/// </summary>
public sealed class ItemFinder(IEnumerable<JellyfinItem> items)
{
    private readonly ILookup<string, JellyfinItem> _byFolder = items.Where(i => i.Folder is not null)
        .ToLookup(i => i.Folder!, StringComparer.OrdinalIgnoreCase);

    private readonly ILookup<int, JellyfinItem> _byTmdb = items.Where(i => i.TmdbId is not null).ToLookup(i => i.TmdbId!.Value);

    public IReadOnlyList<JellyfinItem> FindAll(string folderName, int? tmdbId) =>
        [.. _byFolder[folderName].Concat(tmdbId is { } id ? _byTmdb[id] : []).DistinctBy(i => i.Id)];

    public JellyfinItem? Find(string folderName, int? tmdbId) => FindAll(folderName, tmdbId).FirstOrDefault();
}
