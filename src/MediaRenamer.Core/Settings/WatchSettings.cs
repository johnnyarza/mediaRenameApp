namespace MediaRenamer.Core.Settings;

/// <summary>Settings → Watch folder: folders where downloads arrive, looked at while the app runs.</summary>
public sealed record WatchSettings
{
    /// <summary>Off by default.</summary>
    public bool Enabled { get; init; }

    public IReadOnlyList<string> Folders { get; init; } = [];

    /// <summary>
    /// Off by default: found files wait on the Watch folder page. On: files that come out Ready are renamed and moved into
    /// the library straight away, and the others wait. Moved files can't be seeded any more.
    /// </summary>
    public bool AutoRename { get; init; }

    // Compares the folders by content, so settings read back from the file equal the ones saved.
    public bool Equals(WatchSettings? other) =>
        other is not null && Enabled == other.Enabled && AutoRename == other.AutoRename && Folders.SequenceEqual(other.Folders);

    public override int GetHashCode() => HashCode.Combine(Enabled, AutoRename, Folders.Count);
}
