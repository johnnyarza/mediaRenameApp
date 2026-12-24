namespace MediaRenamer.Core.Parsing;

/// <summary>Facts about the whole name that change how a bare number is read.</summary>
/// <param name="AnimeStyle">The name starts with a [Group] tag, so a bare number is an absolute episode number.</param>
/// <param name="FolderSeason">Season from a "Season N" folder, if any.</param>
/// <param name="TechnicalStart">Where 1080p/WEB-DL/x264… start; numbers after that are not episode numbers.</param>
internal readonly record struct ParseContext(bool AnimeStyle, int? FolderSeason, int TechnicalStart);
