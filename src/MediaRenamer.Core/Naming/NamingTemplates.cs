namespace MediaRenamer.Core.Naming;

/// <summary>The four templates of a naming preset.</summary>
public sealed record NamingTemplates(
    string EpisodeTemplate,
    string ShowFolderTemplate,
    string SeasonFolderTemplate,
    string MovieTemplate);
