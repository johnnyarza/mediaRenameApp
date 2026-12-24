namespace MediaRenamer.Providers.AniList;

/// <summary>An anime as AniList lists it.</summary>
internal sealed record AniListMedia(
    int Id, string? Format, AniListTitle? Title, IReadOnlyList<string>? Synonyms, AniListDate? StartDate,
    int? Episodes = null, AniListRelations? Relations = null);
