using MediaRenamer.Core.Matching;
using MediaRenamer.Core.Metadata;

namespace MediaRenamer.Core.Tests.Matching;

/// <summary>TVmaze or AniList stand-in: listings by searched title, or a failure.</summary>
internal class FakeOtherSource(string name, bool isForAnime) : IOtherSource
{
    public Dictionary<string, List<OtherListing>> Listings { get; } = new(StringComparer.OrdinalIgnoreCase);

    public bool Fails { get; init; }

    public List<string> Asked { get; } = [];

    public string Name => name;

    public bool IsForAnime => isForAnime;

    public Task<IReadOnlyList<OtherListing>> SearchAsync(string title, MatchKind kind, CancellationToken cancellationToken = default)
    {
        Asked.Add($"{kind}:{title}");
        if (Fails)
        {
            throw new MetadataException(MetadataErrorKind.Unavailable, $"Couldn't reach {name}.");
        }

        return Task.FromResult<IReadOnlyList<OtherListing>>(Listings.GetValueOrDefault($"{kind}:{title}") ?? []);
    }
}
