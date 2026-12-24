namespace MediaRenamer.App.Features.Rename;

/// <summary>A subtitle or .nfo shown under its video in the preview, with the grey chip.</summary>
/// <param name="Label">"Subtitle", or "Info" for .nfo files.</param>
/// <param name="NewName">Null while the video has no new name.</param>
public sealed record SidecarRow(string Label, string Name, string? NewName);
