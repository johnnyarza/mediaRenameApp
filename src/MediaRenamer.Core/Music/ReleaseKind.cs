namespace MediaRenamer.Core.Music;

/// <summary>What kind of release an album is, in the order a song's album is preferred: the artist's own album first.</summary>
public enum ReleaseKind
{
    Album,
    Ep,
    Single,
    Soundtrack,
    Other,

    /// <summary>"Now That's What I Call Music!" and other collections: last, the song belongs to its artist's album.</summary>
    Compilation,
}
