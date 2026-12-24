using System.Globalization;
using System.Windows.Data;

namespace MediaRenamer.App.Converters;

/// <summary>
/// Binds a group of RadioButtons to one enum property: each button passes its value as ConverterParameter
/// and is checked when the property has that value.
/// </summary>
public sealed class EnumMatchConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is not null && parameter is string name && string.Equals(value.ToString(), name, StringComparison.Ordinal);

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is true && parameter is string name ? Enum.Parse(targetType, name) : Binding.DoNothing;
}
