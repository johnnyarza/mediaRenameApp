namespace MediaRenamer.App.Features.Rename.FindShow;

/// <summary>What the user picked in Find the show.</summary>
/// <param name="Remember">Use this show for files with the same title from now on.</param>
public sealed record FindShowResult(SearchResult Choice, bool Remember);
