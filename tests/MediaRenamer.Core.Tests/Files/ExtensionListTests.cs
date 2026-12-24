using MediaRenamer.Core.Files;

namespace MediaRenamer.Core.Tests.Files;

public class ExtensionListTests
{
    [Theory]
    [InlineData(".mkv .mp4")]
    [InlineData("mkv mp4")]
    [InlineData(".MKV, .mp4")]
    [InlineData(".mkv;mp4;.mkv")]
    public void Reads_lists_in_any_common_form(string text)
    {
        var set = ExtensionList.Parse(text);

        Assert.Equal(2, set.Count);
        Assert.Contains(".mkv", set);
        Assert.Contains(".MP4", set);
    }

    [Fact]
    public void Normalizes_to_lower_case_with_dots_and_no_duplicates()
    {
        Assert.Equal(".mkv .mp4 .ts", ExtensionList.Normalize("MKV, .mp4;ts .mkv"));
    }

    [Theory]
    [InlineData("", "Add at least one extension")]
    [InlineData(".mkv .m-p4", "\".m-p4\" isn't a file extension.")]
    [InlineData(". .mkv", "\".\" isn't a file extension.")]
    [InlineData(".mkv movie.avi", "\"movie.avi\" isn't a file extension.")]
    public void Explains_invalid_lists(string text, string expectedStart)
    {
        Assert.StartsWith(expectedStart, ExtensionList.Validate(text));
    }

    [Fact]
    public void Accepts_the_default_lists()
    {
        Assert.Null(ExtensionList.Validate(".mkv .mp4 .avi .m4v .ts"));
        Assert.Null(ExtensionList.Validate(".srt .ass .ssa .sub .idx .nfo"));
    }
}
