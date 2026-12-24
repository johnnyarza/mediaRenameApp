namespace MediaRenamer.Providers.AniList;

/// <summary>The entries an anime is linked to (its prequel, sequel, source…).</summary>
internal sealed record AniListRelations(IReadOnlyList<AniListRelation>? Edges);
