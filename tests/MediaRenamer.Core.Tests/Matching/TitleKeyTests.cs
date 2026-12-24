using MediaRenamer.Core.Matching;

namespace MediaRenamer.Core.Tests.Matching;

public class TitleKeyTests
{
    [Theory]
    [InlineData("Breaking Bad", "breaking bad")]
    [InlineData("The Office (U.S.)", "office u s")]
    [InlineData("the.office.u.s", "office u s")]
    [InlineData("Law & Order", "law and order")]
    [InlineData("Pokémon", "pokemon")]
    [InlineData("Grey's Anatomy", "greys anatomy")]
    [InlineData("Frieren: Beyond Journey’s End", "frieren beyond journeys end")]
    [InlineData("The", "the")]
    [InlineData("  ", "")]
    [InlineData(null, "")]
    public void Reduces_titles_to_a_comparable_form(string? title, string expected)
    {
        Assert.Equal(expected, TitleKey.Of(title));
    }

    [Theory]
    [InlineData("bb", "breaking bad", true)]
    [InlineData("got", "game of thrones", true)]
    [InlineData("star trek", "star trek discovery", true)]
    [InlineData("star", "starfleet academy", false)]
    [InlineData("breaking bad", "breaking bad", false)]
    [InlineData("b", "breaking bad", false)]
    [InlineData("seinfeld", "breaking bad", false)]
    public void Recognizes_short_forms_of_a_title(string shortKey, string longKey, bool expected)
    {
        Assert.Equal(expected, TitleKey.IsShortFormOf(shortKey, longKey));
    }
}
