using System.Windows;
using System.Windows.Controls;

namespace MediaRenamer.App.Features.Settings.Sections;

public partial class NamingSection
{
    /// <summary>The template box the token chips insert into: the last one that had focus.</summary>
    private TextBox? _target;

    public NamingSection()
    {
        InitializeComponent();
        _target = EpisodeBox;
    }

    private void TemplateBox_GotKeyboardFocus(object sender, RoutedEventArgs e) => _target = (TextBox)sender;

    private void TokenChip_Click(object sender, RoutedEventArgs e)
    {
        if (_target is null || ((FrameworkElement)sender).DataContext is not string token)
        {
            return;
        }

        // SelectedText replaces the selection (or inserts at the caret) and leaves the caret after it.
        _target.Focus();
        _target.SelectedText = token;
        _target.CaretIndex = _target.SelectionStart + _target.SelectionLength;
        _target.SelectionLength = 0;
    }
}
