namespace MediaRenamer.Providers.AniList;

/// <summary>The "data" of an answer: a search page, or one entry.</summary>
internal sealed record AniListData(AniListPage? Page, AniListMedia? Media = null);
