using MediaRenamer.Core.Metadata;

namespace MediaRenamer.Core.Tests.Matching;

/// <summary>AniList stand-in that also knows which entry each one continues.</summary>
internal sealed class FakePrequelSource(string name) : FakeOtherSource(name, isForAnime: true), IPrequelSource
{
    public Dictionary<int, OtherListing> Prequels { get; } = [];

    public Task<OtherListing?> GetPrequelAsync(int id, CancellationToken cancellationToken = default)
    {
        Asked.Add($"prequel:{id}");
        return Task.FromResult(Prequels.GetValueOrDefault(id));
    }
}
