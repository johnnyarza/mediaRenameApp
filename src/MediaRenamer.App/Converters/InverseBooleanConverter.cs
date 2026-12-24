using System.Globalization;
using System.Windows.Data;

namespace MediaRenamer.App.Converters;

/// <summary>true ↔ false, for a radio button that stands for the "false" choice.</summary>
public sealed class InverseBooleanConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value is not true;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => value is not true;
}
