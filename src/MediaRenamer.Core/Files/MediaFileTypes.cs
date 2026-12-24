namespace MediaRenamer.Core.Files;

/// <summary>
/// Extensions of media files: video, audio, subtitles and disc images. Clean-ups never treat these as leftovers, whatever
/// the leftover list in Settings says: a folder holding one is never removed.
/// </summary>
public static class MediaFileTypes
{
    public static readonly IReadOnlySet<string> Known = ExtensionList.Parse(
        ".mkv .mp4 .m4v .avi .ts .m2ts .mts .mov .wmv .flv .webm .mpg .mpeg .vob .ogv .3gp .divx .rmvb "
        + ".iso .img "
        + ".mp3 .flac .m4a .aac .ogg .opus .wav .wma .alac .ape .dsf "
        + ".srt .ass .ssa .sub .idx .vtt .sup .smi");
}
