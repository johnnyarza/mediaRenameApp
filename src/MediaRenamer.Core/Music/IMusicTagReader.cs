namespace MediaRenamer.Core.Music;

/// <summary>Reads the tags of music files (MP3, FLAC, M4A, Ogg, Opus).</summary>
public interface IMusicTagReader
{
    /// <summary>The file's tags; <see cref="MusicTags.Empty"/> when it has none or can't be read.</summary>
    MusicTags Read(string path);

    /// <summary>The front cover the file holds (or its first picture), or null.</summary>
    AlbumCover? ReadCover(string path);
}
