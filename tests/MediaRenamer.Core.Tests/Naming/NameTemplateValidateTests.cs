using MediaRenamer.Core.Naming;

namespace MediaRenamer.Core.Tests.Naming;

public class NameTemplateValidateTests
{
    [Theory]
    [InlineData("{Show} - S{Season:00}E{Episode:00} - {Title}", TemplateKind.Episode)]
    [InlineData("{Show} ({Year}) - s{Season:00}e{Episode:00} - {Title}", TemplateKind.Episode)]
    [InlineData("{Show} - {Absolute:000} - {Title} [{Resolution}]", TemplateKind.Episode)]
    [InlineData("{show} - S{season:00}E{episode:00}", TemplateKind.Episode)]
    [InlineData("{Show} ({Year})", TemplateKind.ShowFolder)]
    [InlineData("Season {Season:00}", TemplateKind.SeasonFolder)]
    [InlineData("Season {Season}", TemplateKind.SeasonFolder)]
    [InlineData("{Title} ({Year})", TemplateKind.Movie)]
    [InlineData("{Disc}-{Track:00} - {Title}", TemplateKind.Track)]
    [InlineData("{Track:000} {Artist} - {Title}", TemplateKind.Track)]
    [InlineData("{AlbumArtist}", TemplateKind.ArtistFolder)]
    [InlineData("{Album} ({Year})", TemplateKind.AlbumFolder)]
    public void Accepts_valid_templates(string template, TemplateKind kind)
    {
        Assert.Null(NameTemplate.Validate(template, kind));
    }

    [Theory]
    [InlineData("", TemplateKind.Episode, "Can't be empty.")]
    [InlineData("{Disc} - {Artist}", TemplateKind.Track, "Must include {Track} or {Title}.")]
    [InlineData("{Artist}", TemplateKind.ArtistFolder, "{Artist} can't be used here. Allowed: {AlbumArtist}.")]
    [InlineData("{Year}", TemplateKind.AlbumFolder, "Must include {Album}.")]
    [InlineData("   ", TemplateKind.Movie, "Can't be empty.")]
    [InlineData("{Show}\\{Title}", TemplateKind.Episode, "Can't contain")]
    [InlineData("{Show} - {Title}", TemplateKind.Episode, "Must include {Episode} or {Absolute}.")]
    [InlineData("{Year}", TemplateKind.ShowFolder, "Must include {Show}.")]
    [InlineData("Season", TemplateKind.SeasonFolder, "Must include {Season}.")]
    [InlineData("{Show} - S{Season:00}E{Episode:00} - {Name}", TemplateKind.Episode, "{Name} can't be used here.")]
    [InlineData("{Show} ({Year}) {Title}", TemplateKind.ShowFolder, "{Title} can't be used here.")]
    [InlineData("{Show} - S{Season:00}E{Episode:00", TemplateKind.Episode, "A { has no matching }.")]
    [InlineData("{Show} - S{Season{Episode}", TemplateKind.Episode, "A { has no matching }.")]
    [InlineData("{Show} - E{Episode}}", TemplateKind.Episode, "A } has no matching {.")]
    [InlineData("{Show} {} E{Episode}", TemplateKind.Episode, "Empty {}")]
    [InlineData("{Show:00} E{Episode}", TemplateKind.Episode, "only numbers take a format")]
    [InlineData("{Show} E{Episode:xx}", TemplateKind.Episode, "only numbers take a format")]
    public void Explains_what_is_wrong(string template, TemplateKind kind, string expectedText)
    {
        var error = NameTemplate.Validate(template, kind);

        Assert.NotNull(error);
        Assert.Contains(expectedText, error);
    }
}
