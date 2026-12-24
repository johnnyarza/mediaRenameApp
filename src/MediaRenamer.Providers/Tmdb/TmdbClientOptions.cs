namespace MediaRenamer.Providers.Tmdb;

/// <summary>Tuning for <see cref="TmdbClient"/>. The defaults suit the app; tests shorten the delays.</summary>
public sealed record TmdbClientOptions
{
    /// <summary>Tries per request when TMDB is busy (429) or has a server error (5xx), including the first.</summary>
    public int MaxAttempts { get; init; } = 3;

    /// <summary>Wait before a retry, multiplied by the attempt number. TMDB's Retry-After header wins when present.</summary>
    public TimeSpan RetryDelay { get; init; } = TimeSpan.FromSeconds(1);

    /// <summary>Longest wait accepted from a Retry-After header.</summary>
    public TimeSpan MaxRetryDelay { get; init; } = TimeSpan.FromSeconds(10);

    /// <summary>Requests sent at the same time. TMDB allows about 40 per second; a batch of files stays well below that.</summary>
    public int MaxConcurrentRequests { get; init; } = 8;

    /// <summary>Language of titles and names. The app uses English only.</summary>
    public string Language { get; init; } = "en-US";
}
