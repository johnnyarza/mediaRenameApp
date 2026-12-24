namespace MediaRenamer.App.Features.Rename;

/// <summary>What the files in a group look like from their names, before matching.</summary>
public enum GroupKind
{
    /// <summary>Episodes of a TV show or anime.</summary>
    Show,

    Movie,

    /// <summary>Neither an episode number nor a year was found: the user picks a show or movie.</summary>
    Unknown,

    /// <summary>Music files of one album, named from their tags.</summary>
    Album,
}
