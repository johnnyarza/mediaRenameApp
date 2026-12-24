namespace MediaRenamer.Core.Parsing;

/// <summary>What a file name looks like it contains.</summary>
public enum MediaKind
{
    /// <summary>No episode number and no year: could be a movie without a year, or anything else.</summary>
    Unknown,

    /// <summary>An episode of a TV show or anime.</summary>
    Episode,

    /// <summary>A movie (a title followed by a year, with no episode number).</summary>
    Movie,
}
