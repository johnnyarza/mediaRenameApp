namespace MediaRenamer.Core.Planning;

/// <summary>The status chip of a row in the rename preview.</summary>
public enum RenameStatus
{
    /// <summary>The new name is known and nothing needs a look.</summary>
    Ready,

    /// <summary>The app guessed something (the episode, the show or the numbering): the user should check the row.</summary>
    Check,

    /// <summary>Two files would get the same name, or a file with the new name already exists.</summary>
    Conflict,

    /// <summary>No show, movie or episode was found for the file.</summary>
    NoMatch,
}
