using MediaRenamer.Core.Files;

namespace MediaRenamer.Core.Tests.Files;

public class NaturalComparerTests
{
    [Fact]
    public void Sorts_numbers_by_value()
    {
        string[] names =
        [
            "Black Clover - 170 - The Faraway Future.mkv",
            "Black Clover - 17 - Destroyer.mkv",
            "Black Clover - 169 - The Devil-Binding Ritual.mkv",
            "black clover - 2 - Asta.mkv",
            "Black Clover - 016 - Wizard King.mkv",
        ];

        Assert.Equal(
            [
                "black clover - 2 - Asta.mkv",
                "Black Clover - 016 - Wizard King.mkv",
                "Black Clover - 17 - Destroyer.mkv",
                "Black Clover - 169 - The Devil-Binding Ritual.mkv",
                "Black Clover - 170 - The Faraway Future.mkv",
            ],
            names.Order(NaturalComparer.Instance));
    }

    [Theory]
    [InlineData("Show S01E09.mkv", "Show S01E10.mkv")]
    [InlineData("Show 1.mkv", "Show 01.mkv")]
    [InlineData("a 99999999999999999999.mkv", "a 100000000000000000000.mkv")]
    public void Puts_the_first_name_first(string first, string second)
    {
        Assert.True(NaturalComparer.Instance.Compare(first, second) < 0);
        Assert.True(NaturalComparer.Instance.Compare(second, first) > 0);
    }
}
