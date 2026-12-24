using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace MediaRenamer.App.Converters;

/// <summary>
/// Hides an element when the bound value is null (a missing poster, no selected group).
/// With ConverterParameter "Inverse" it does the opposite: shown only while the value is null.
/// </summary>
public sealed class NullToCollapsedConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var visible = value is not null;
        if (parameter is "Inverse")
        {
            visible = !visible;
        }

        return visible ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
