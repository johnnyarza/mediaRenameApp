namespace MediaRenamer.Core.Settings;

/// <summary>Ready-made naming templates for a media server. Editing a template switches to <see cref="Custom"/>.</summary>
public enum NamingPreset
{
    Jellyfin,
    Plex,
    Kodi,
    Custom,
}
