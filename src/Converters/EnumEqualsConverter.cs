using System.Globalization;
using System.Windows.Data;

namespace Imgo.Converters;

public sealed class EnumEqualsConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is null || parameter is null)
            return false;
        var paramStr = parameter.ToString();
        if (string.IsNullOrEmpty(paramStr))
            return false;
        return string.Equals(value.ToString(), paramStr, StringComparison.OrdinalIgnoreCase);
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not true || parameter is null)
            return Binding.DoNothing;
        var paramStr = parameter.ToString();
        if (string.IsNullOrEmpty(paramStr))
            return Binding.DoNothing;
        if (targetType.IsEnum && Enum.TryParse(targetType, paramStr, true, out var result))
            return result;
        return Binding.DoNothing;
    }
}
