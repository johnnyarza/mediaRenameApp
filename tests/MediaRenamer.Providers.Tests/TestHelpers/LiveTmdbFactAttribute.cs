namespace MediaRenamer.Providers.Tests.TestHelpers;

/// <summary>
/// A test that talks to the real TMDB. It runs only when the TMDB_API_KEY environment variable is set,
/// so the normal test run needs no key and no internet:
/// <code>$env:TMDB_API_KEY = "…"; dotnet test</code>
/// </summary>
internal sealed class LiveTmdbFactAttribute : FactAttribute
{
    public const string KeyVariable = "TMDB_API_KEY";

    public LiveTmdbFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(KeyVariable)))
        {
            Skip = $"Set {KeyVariable} to run tests against the real TMDB.";
        }
    }
}
