using System.Collections;
using MediaRenamer.Core.Files;

namespace MediaRenamer.App.Features.Rename;

/// <summary>Order of the rows on the Rename screen: by group, then by file name with numbers by value ("17" after "9").</summary>
public sealed class RenameRowOrder : IComparer
{
    public int Compare(object? x, object? y)
    {
        if (x is not RenameRow a || y is not RenameRow b)
        {
            return 0;
        }

        var byGroup = a.Group.Order.CompareTo(b.Group.Order);
        return byGroup != 0 ? byGroup : NaturalComparer.Instance.Compare(a.Item.Name, b.Item.Name);
    }
}
