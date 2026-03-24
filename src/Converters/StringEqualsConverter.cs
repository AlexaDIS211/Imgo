using System.Globalization;
using System.Windows.Data;

namespace Imgo.Converters;

/// <summary>
/// Converts value to true when it equals ConverterParameter (case-insensitive).
/// ConvertBack: returns ConverterParameter when value is true.
/// </summary>
public sealed class StringEqualsConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is null && parameter is null) return true;
        if (value is null || parameter is null) return false;
        return string.Equals(value.ToString(), parameter.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is true && parameter is not null)
            return parameter.ToString();
        return System.Windows.Data.Binding.DoNothing;
    }
}
