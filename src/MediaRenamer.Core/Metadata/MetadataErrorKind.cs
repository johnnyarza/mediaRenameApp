namespace MediaRenamer.Core.Metadata;

/// <summary>Why a metadata request failed; each one gets its own message in the app.</summary>
public enum MetadataErrorKind
{
    /// <summary>No API key has been entered yet.</summary>
    MissingKey,

    /// <summary>The provider rejected the API key.</summary>
    InvalidKey,

    /// <summary>The show, season or movie doesn't exist (for example a season TMDB doesn't list).</summary>
    NotFound,

    /// <summary>Too many requests, even after waiting and retrying.</summary>
    RateLimited,

    /// <summary>No connection, a timeout, or a server error.</summary>
    Unavailable,

    /// <summary>The provider answered with something that couldn't be read.</summary>
    BadResponse,
}
