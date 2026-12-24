namespace MediaRenamer.Providers.AniList;

/// <summary>An anime's romaji, English and native titles.</summary>
internal sealed record AniListTitle(string? Romaji, string? English, string? Native);
