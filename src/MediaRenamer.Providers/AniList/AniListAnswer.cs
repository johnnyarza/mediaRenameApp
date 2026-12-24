namespace MediaRenamer.Providers.AniList;

/// <summary>The answer of the search query: <c>{"data":{"Page":{"media":[…]}}}</c>.</summary>
internal sealed record AniListAnswer(AniListData? Data);
