namespace MediaRenamer.Core.Settings;

/// <summary>The tracker server on the NAS. Null values mean it isn't set up.</summary>
public sealed record TrackerSettings
{
    /// <summary>For example http://192.168.1.50:8085.</summary>
    public string? Address { get; init; }

    /// <summary>The access key, encrypted with <see cref="Security.ISecretProtector"/>.</summary>
    public string? AccessKeyProtected { get; init; }

    /// <summary>Say in the menu and the Move dialog that no tracker is set up. Turned off by "Don't remind me".</summary>
    public bool RemindWhenNotSetUp { get; init; } = true;
}
