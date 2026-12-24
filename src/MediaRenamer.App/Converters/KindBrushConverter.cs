using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace MediaRenamer.App.Converters;

/// <summary>
/// The colour of a group's kind, from its label: TV show blue, Anime purple, Movie amber, Album green, grey otherwise.
/// Used by the kind chip and the rail beside the group's files; with ConverterParameter "Soft", the chip's background.
/// </summary>
public sealed class KindBrushConverter : IValueConverter
{
    private static readonly Dictionary<string, Color> Colors = new(StringComparer.Ordinal)
    {
        ["TV show"] = Color.FromRgb(0x60, 0xCD, 0xFF),
        ["Anime"] = Color.FromRgb(0xC6, 0x9C, 0xF2),
        ["Movie"] = Color.FromRgb(0xF7, 0xC5, 0x6B),
        ["Album"] = Color.FromRgb(0x6C, 0xCB, 0x5F),
    };

    private static readonly Color Other = Color.FromRgb(0x9E, 0x9E, 0x9E);

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var color = value is string label && Colors.TryGetValue(label, out var known) ? known : Other;
        if (parameter is "Soft")
        {
            color.A = 0x33;
        }

        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
