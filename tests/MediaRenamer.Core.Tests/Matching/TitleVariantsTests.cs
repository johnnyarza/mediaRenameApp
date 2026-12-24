using MediaRenamer.Core.Matching;

namespace MediaRenamer.Core.Tests.Matching;

public class TitleVariantsTests
{
    [Theory]
    [InlineData("Fast & Furious", "Fast & Furious|Fast and Furious")]
    [InlineData("Law and Order", "Law and Order|Law & Order")]
    [InlineData("Kono Subarashii Sekai ni Shukufuku wo!- Kurenai Densetsu", "Kono Subarashii Sekai ni Shukufuku wo!- Kurenai Densetsu|Kono Subarashii Sekai ni Shukufuku wo Kurenai Densetsu")]
    [InlineData("Dune", "Dune")]
    public void Gives_the_title_then_its_other_spellings(string title, string expected) =>
        Assert.Equal(expected.Split('|'), TitleVariants.For(title));
}
