namespace MediaRenamer.Core.Music;

/// <summary>Writes tags to music files (MP3, FLAC, M4A, Ogg, Opus).</summary>
public interface IMusicTagWriter
{
    /// <summary>Writes the fields of <paramref name="edit"/> to the file and saves it.</summary>
    /// <exception cref="IOException">The file couldn't be written: in use, read-only, or not a music file it can tag.</exception>
    /// <exception cref="UnauthorizedAccessException">No permission to change the file.</exception>
    void Write(string path, TagEdit edit);
}
