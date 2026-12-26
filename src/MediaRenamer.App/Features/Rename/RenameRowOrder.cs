using System.Collections;
using MediaRenamer.Core.Files;
using MediaRenamer.Core.Planning;

namespace MediaRenamer.App.Features.Rename;

/// <summary>
/// Order of the rows on the Rename screen. The rows stay in their show, movie or album, sorted inside it by the chosen
/// column (file names with numbers by value: "17" after "9"), then by file name. Groups keep the order they came in,
/// except by status: then the groups with the files that need a look come first, as those files do in each group.
/// </summary>
public sealed class RenameRowOrder(RenameSortColumn column = RenameSortColumn.None, bool descending = false) : IComparer
{
    public RenameSortColumn Column { get; } = column;

    public bool Descending { get; } = descending;

    public int Compare(object? x, object? y)
    {
        if (x is not RenameRow a || y is not RenameRow b)
        {
            return 0;
        }

        if (a.Group != b.Group)
        {
            var byWorst = Column == RenameSortColumn.Status ? Flip(WorstRank(a.Group).CompareTo(WorstRank(b.Group))) : 0;
            return byWorst != 0 ? byWorst : a.Group.Order.CompareTo(b.Group.Order);
        }

        var byColumn = Flip(Column switch
        {
            RenameSortColumn.Status => Rank(a).CompareTo(Rank(b)),
            RenameSortColumn.Original => NaturalComparer.Instance.Compare(a.Item.Name, b.Item.Name),
            RenameSortColumn.NewName => NaturalComparer.Instance.Compare(a.NewName ?? string.Empty, b.NewName ?? string.Empty),
            RenameSortColumn.Number => NaturalComparer.Instance.Compare(a.NumberText, b.NumberText),
            _ => 0,
        });
        return byColumn != 0 ? byColumn : NaturalComparer.Instance.Compare(a.Item.Name, b.Item.Name);
    }

    private int Flip(int comparison) => Descending ? -comparison : comparison;

    /// <summary>What needs a look first: no match, conflict, check, ready, then files not worked out or left out.</summary>
    private static int Rank(RenameRow row) => !row.IsIncluded ? 5 : row.Status switch
    {
        RenameStatus.NoMatch => 0,
        RenameStatus.Conflict => 1,
        RenameStatus.Check => 2,
        RenameStatus.Ready => 3,
        _ => 4,
    };

    private static int WorstRank(RenameGroup group) => group.Rows.Count == 0 ? 5 : group.Rows.Min(Rank);
}
