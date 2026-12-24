namespace MediaRenamer.Providers.AniList;

/// <summary>One page of search results.</summary>
internal sealed record AniListPage(IReadOnlyList<AniListMedia>? Media);
