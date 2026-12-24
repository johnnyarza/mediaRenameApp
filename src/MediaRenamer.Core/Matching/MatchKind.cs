namespace MediaRenamer.Core.Matching;

/// <summary>What a group of files was matched to.</summary>
public enum MatchKind
{
    /// <summary>A TV show or anime: files are named by season and episode.</summary>
    Show,

    Movie,
}
