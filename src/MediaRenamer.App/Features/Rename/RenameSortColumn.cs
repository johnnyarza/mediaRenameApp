namespace MediaRenamer.App.Features.Rename;

/// <summary>The column the Rename list is sorted by (its heading was clicked).</summary>
public enum RenameSortColumn
{
    /// <summary>The order the files came in: by group, then by file name.</summary>
    None,
    Status,
    Original,
    NewName,
    Number,
}
