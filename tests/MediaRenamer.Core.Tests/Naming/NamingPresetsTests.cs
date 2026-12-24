using MediaRenamer.Core.Naming;
using MediaRenamer.Core.Settings;

namespace MediaRenamer.Core.Tests.Naming;

public class NamingPresetsTests
{
    [Theory]
    [InlineData(NamingPreset.Jellyfin)]
    [InlineData(NamingPreset.Plex)]
    [InlineData(NamingPreset.Kodi)]
    public void Every_preset_template_is_valid(NamingPreset preset)
    {
        var templates = NamingPresets.For(preset)!;

        Assert.Null(NameTemplate.Validate(templates.EpisodeTemplate, TemplateKind.Episode));
        Assert.Null(NameTemplate.Validate(templates.ShowFolderTemplate, TemplateKind.ShowFolder));
        Assert.Null(NameTemplate.Validate(templates.SeasonFolderTemplate, TemplateKind.SeasonFolder));
        Assert.Null(NameTemplate.Validate(templates.MovieTemplate, TemplateKind.Movie));
    }

    [Fact]
    public void Default_settings_use_the_jellyfin_preset()
    {
        var naming = new NamingSettings();

        Assert.Equal(NamingPreset.Jellyfin, naming.Preset);
        Assert.Equal(NamingPreset.Jellyfin, NamingPresets.Detect(NamingPresets.TemplatesOf(naming)));
    }

    [Fact]
    public void Applying_a_preset_replaces_the_templates()
    {
        var plex = NamingPresets.Apply(new NamingSettings(), NamingPreset.Plex);

        Assert.Equal(NamingPreset.Plex, plex.Preset);
        Assert.Equal(NamingPresets.Plex.EpisodeTemplate, plex.EpisodeTemplate);
    }

    [Fact]
    public void Applying_custom_keeps_the_templates()
    {
        var edited = new NamingSettings { EpisodeTemplate = "{Show} E{Episode}" };

        var custom = NamingPresets.Apply(edited, NamingPreset.Custom);

        Assert.Equal(NamingPreset.Custom, custom.Preset);
        Assert.Equal("{Show} E{Episode}", custom.EpisodeTemplate);
    }

    [Fact]
    public void Edited_templates_are_detected_as_custom()
    {
        var edited = NamingPresets.Jellyfin with { EpisodeTemplate = "{Show} E{Episode}" };

        Assert.Equal(NamingPreset.Custom, NamingPresets.Detect(edited));
    }
}
