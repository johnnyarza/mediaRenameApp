namespace MediaRenamer.Core.Renaming;

/// <summary>A file that belongs to a video, such as its subtitles or .nfo, renamed along with it.</summary>
/// <param name="Path">Full path of the file.</param>
/// <param name="Suffix">What follows the video's name, kept in the new name: ".srt", ".en.srt", ".en.forced.ass".</param>
public sealed record SidecarFile(string Path, string Suffix)
{
    /// <summary>The file's new path next to the video's new path: the video's new name plus <see cref="Suffix"/>.</summary>
    public string TargetFor(string videoTargetPath) =>
        System.IO.Path.Combine(
            System.IO.Path.GetDirectoryName(videoTargetPath) ?? string.Empty,
            System.IO.Path.GetFileNameWithoutExtension(videoTargetPath) + Suffix);
}
