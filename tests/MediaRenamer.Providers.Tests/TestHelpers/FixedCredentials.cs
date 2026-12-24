using MediaRenamer.Providers.Tmdb;

namespace MediaRenamer.Providers.Tests.TestHelpers;

internal sealed class FixedCredentials(string? key) : ITmdbCredentials
{
    public string? Key { get; set; } = key;
}
