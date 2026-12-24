namespace MediaRenamer.Core.Settings;

/// <summary>Which files the app picks up. Lists are space-separated, as typed in Settings (see <see cref="Files.ExtensionList"/>).</summary>
public sealed record FileSettings
{
    /// <summary>Files added to the rename list when a folder is added.</summary>
    public string VideoExtensions { get; init; } = ".mkv .mp4 .avi .m4v .ts";

    /// <summary>Music files added to the rename list; they are named from their tags.</summary>
    public string MusicExtensions { get; init; } = ".mp3 .flac .m4a .ogg .opus";

    /// <summary>Files next to a video with the same name, renamed along with it (keeping language tags such as ".en.srt").</summary>
    public string SidecarExtensions { get; init; } = ".srt .ass .ssa .sub .idx .nfo";
}
