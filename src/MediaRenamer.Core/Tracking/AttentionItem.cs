namespace MediaRenamer.Core.Tracking;

/// <summary>A folder or file the tracker couldn't place ("Needs attention", GET /api/attention).</summary>
/// <param name="Library">"Tv", "Anime" or "Movies".</param>
/// <param name="Path">Folder or file path under the library folder.</param>
public sealed record AttentionItem(string Library, string Path, string Problem);
