namespace MediaRenamer.Providers.AniList;

/// <summary>One link: "PREQUEL", "SEQUEL", "PARENT", "SIDE_STORY"…, and the entry linked to.</summary>
internal sealed record AniListRelation(string? RelationType, AniListMedia? Node);
