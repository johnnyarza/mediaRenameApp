using MediaRenamer.Core.Metadata;

namespace MediaRenamer.Core.Tests.Matching;

/// <summary>TVmaze stand-in that can also list episodes (only searched in these tests).</summary>
internal sealed class FakeEpisodeSource(string name) : FakeOtherSource(name, isForAnime: false), IEpisodeSource
{
    public Task<ShowDetails> GetShowAsync(int showId, CancellationToken cancellationToken = default) => throw new NotSupportedException();

    public Task<SeasonDetails> GetSeasonAsync(int showId, int seasonNumber, CancellationToken cancellationToken = default) => throw new NotSupportedException();
}
