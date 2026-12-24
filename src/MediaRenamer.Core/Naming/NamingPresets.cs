using MediaRenamer.Core.Settings;

namespace MediaRenamer.Core.Naming;

/// <summary>Templates recommended by each media server's naming guide.</summary>
public static class NamingPresets
{
    /// <summary>jellyfin.org/docs: "Show (Year)\Season 01\Show - S01E01 - Title".</summary>
    public static NamingTemplates Jellyfin { get; } = new(
        "{Show} - S{Season:00}E{Episode:00} - {Title}",
        "{Show} ({Year})",
        "Season {Season:00}",
        "{Title} ({Year})");

    /// <summary>support.plex.tv: "Show (Year)\Season 01\Show (Year) - s01e01 - Title".</summary>
    public static NamingTemplates Plex { get; } = new(
        "{Show} ({Year}) - s{Season:00}e{Episode:00} - {Title}",
        "{Show} ({Year})",
        "Season {Season:00}",
        "{Title} ({Year})");

    /// <summary>kodi.wiki: "Show (Year)\Season 1\Show S01E01 Title".</summary>
    public static NamingTemplates Kodi { get; } = new(
        "{Show} S{Season:00}E{Episode:00} {Title}",
        "{Show} ({Year})",
        "Season {Season}",
        "{Title} ({Year})");

    /// <summary>The templates of <paramref name="preset"/>; null for <see cref="NamingPreset.Custom"/>.</summary>
    public static NamingTemplates? For(NamingPreset preset) => preset switch
    {
        NamingPreset.Jellyfin => Jellyfin,
        NamingPreset.Plex => Plex,
        NamingPreset.Kodi => Kodi,
        _ => null,
    };

    /// <summary>The preset whose templates are exactly <paramref name="templates"/>, or Custom.</summary>
    public static NamingPreset Detect(NamingTemplates templates)
    {
        foreach (var preset in new[] { NamingPreset.Jellyfin, NamingPreset.Plex, NamingPreset.Kodi })
        {
            if (For(preset) == templates)
            {
                return preset;
            }
        }

        return NamingPreset.Custom;
    }

    /// <summary>Applies <paramref name="preset"/>'s templates to <paramref name="naming"/> (Custom keeps the current ones).</summary>
    public static NamingSettings Apply(NamingSettings naming, NamingPreset preset)
    {
        var templates = For(preset);
        return templates is null
            ? naming with { Preset = NamingPreset.Custom }
            : naming with
            {
                Preset = preset,
                EpisodeTemplate = templates.EpisodeTemplate,
                ShowFolderTemplate = templates.ShowFolderTemplate,
                SeasonFolderTemplate = templates.SeasonFolderTemplate,
                MovieTemplate = templates.MovieTemplate,
            };
    }

    public static NamingTemplates TemplatesOf(NamingSettings naming) =>
        new(naming.EpisodeTemplate, naming.ShowFolderTemplate, naming.SeasonFolderTemplate, naming.MovieTemplate);
}
