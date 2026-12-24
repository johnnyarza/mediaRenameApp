using MediaRenamer.Core.Library;

namespace MediaRenamer.Tracker.Data;

/// <summary>A library folder the service scans, as the container sees it.</summary>
public sealed class LibraryRoot
{
    public int Id { get; set; }

    public LibraryKind Kind { get; set; }

    public required string Path { get; set; }
}
