namespace MediaRenamer.Core.Tests.Parsing;

/// <summary>Helpers that keep the parser test tables short.</summary>
internal static class ParseHelpers
{
    /// <summary>"1,2,3" → [1, 2, 3]; used for episode lists in [InlineData].</summary>
    public static int[] Numbers(string commaSeparated) =>
        commaSeparated.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(int.Parse)
            .ToArray();
}
