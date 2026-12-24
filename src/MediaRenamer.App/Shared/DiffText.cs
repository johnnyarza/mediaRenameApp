using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using MediaRenamer.Core.Renaming;

namespace MediaRenamer.App.Shared;

/// <summary>
/// Shows a name's <see cref="DiffPart"/>s in a TextBlock: <c>DiffText.Parts="{Binding Before}"</c> strikes out the parts
/// that changed; with <c>DiffText.IsAfter="True"</c> they are marked in the accent colour instead.
/// </summary>
public static class DiffText
{
    public static readonly DependencyProperty PartsProperty = DependencyProperty.RegisterAttached(
        "Parts", typeof(IReadOnlyList<DiffPart>), typeof(DiffText), new PropertyMetadata(null, OnChanged));

    public static readonly DependencyProperty IsAfterProperty = DependencyProperty.RegisterAttached(
        "IsAfter", typeof(bool), typeof(DiffText), new PropertyMetadata(false, OnChanged));

    public static IReadOnlyList<DiffPart>? GetParts(DependencyObject element) => (IReadOnlyList<DiffPart>?)element.GetValue(PartsProperty);

    public static void SetParts(DependencyObject element, IReadOnlyList<DiffPart>? value) => element.SetValue(PartsProperty, value);

    public static bool GetIsAfter(DependencyObject element) => (bool)element.GetValue(IsAfterProperty);

    public static void SetIsAfter(DependencyObject element, bool value) => element.SetValue(IsAfterProperty, value);

    private static void OnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not TextBlock text)
        {
            return;
        }

        var after = GetIsAfter(text);
        text.Inlines.Clear();
        foreach (var part in GetParts(text) ?? [])
        {
            var run = new Run(part.Text);
            if (part.Changed && after)
            {
                run.FontWeight = FontWeights.SemiBold;
                run.SetResourceReference(TextElement.ForegroundProperty, "AccentTextFillColorPrimaryBrush");
                run.SetResourceReference(TextElement.BackgroundProperty, "DiffAddedBackground");
            }
            else if (part.Changed)
            {
                run.TextDecorations = TextDecorations.Strikethrough;
            }

            text.Inlines.Add(run);
        }
    }
}
