using System.Globalization;
using MediaRenamer.Core.Parsing;

namespace MediaRenamer.Core.Tests.Parsing;

/// <summary>
/// File names in the shapes found in a real library and torrents folder (the words made up), each with what the parser should read,
/// checked by hand. One line per name in <c>RealNames/*.tsv</c>: add a line whenever a real name is read wrong (with made-up words).
/// </summary>
public sealed class RealNamesTests
{
    private const string Root = @"\\nas\share\";

    public static TheoryData<string, string> Names()
    {
        var data = new TheoryData<string, string>();
        foreach (var file in Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "Parsing", "RealNames"), "*.tsv").Order())
        {
            foreach (var line in File.ReadLines(file).Where(l => l.Length > 0 && !l.StartsWith('#')))
            {
                var columns = line.Split('\t');
                data.Add(columns[0], string.Join(" | ", columns[1..]));
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void Reads_a_real_name_as_checked(string path, string expected)
    {
        var parsed = FileNameParser.Parse(Root + path);

        Assert.Equal(expected, Describe(parsed));
    }

    [Fact]
    public void Has_at_least_100_names_of_tv_and_anime()
    {
        var names = Names().Select(row => (string)row[0]).ToList();

        Assert.True(names.Count(n => n.StartsWith(@"Media\TvShows\", StringComparison.Ordinal)) >= 100);
        Assert.True(names.Count(n => n.StartsWith(@"Media\Animes\", StringComparison.Ordinal)) >= 100);
    }

    /// <summary>Same columns as the data files, so a failure shows the two lines side by side.</summary>
    private static string Describe(ParsedName parsed) => string.Join(" | ",
        parsed.Kind,
        parsed.Title,
        parsed.Year?.ToString(CultureInfo.InvariantCulture),
        parsed.Season?.ToString(CultureInfo.InvariantCulture),
        string.Join(',', parsed.Episodes),
        parsed.Numbering,
        parsed.Confidence,
        parsed.Edition,
        parsed.Part?.ToString(CultureInfo.InvariantCulture));
}
