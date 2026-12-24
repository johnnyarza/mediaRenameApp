using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;

namespace MediaRenamer.App.Features.Rename;

/// <summary>
/// The widths of the rename list's "Original file" and "New name" columns, shared by the heading (where they are dragged)
/// and every row, and by both rename lists, so they line up. As proportions (star widths), so they follow the window.
/// </summary>
public sealed partial class RenameColumns : ObservableObject
{
    public static RenameColumns Shared { get; } = new();

    [ObservableProperty]
    private GridLength _original = new(1, GridUnitType.Star);

    [ObservableProperty]
    private GridLength _newName = new(1, GridUnitType.Star);
}
