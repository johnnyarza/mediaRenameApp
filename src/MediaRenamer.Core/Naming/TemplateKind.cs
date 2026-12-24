namespace MediaRenamer.Core.Naming;

/// <summary>Which name a template builds; each kind accepts different tokens.</summary>
public enum TemplateKind
{
    Episode,
    ShowFolder,
    SeasonFolder,
    Movie,

    /// <summary>A music file: "05 - Title".</summary>
    Track,

    /// <summary>The artist folder in the music library.</summary>
    ArtistFolder,

    /// <summary>The album folder inside the artist folder.</summary>
    AlbumFolder,
}
