using System;
using System.Globalization;
using System.Windows.Data;

namespace Imgo.Converters;

/// <summary>
/// Converts Slider Value, Minimum, Maximum and track width to fill width in pixels.
/// Used in step slider template for the filled portion of the track.
/// </summary>
public sealed class SliderFillWidthConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        if (values is null || values.Length < 4)
            return 0.0;

        double value = ToDouble(values[0]);
        double minimum = ToDouble(values[1]);
        double maximum = ToDouble(values[2]);
        double trackWidth = ToDouble(values[3]);

        if (trackWidth <= 0)
            return 0.0;

        double range = maximum - minimum;
        if (range <= 0)
            return 0.0;

        double ratio = (value - minimum) / range;
        ratio = Math.Clamp(ratio, 0, 1);
        return ratio * trackWidth;
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
        => throw new NotImplementedException();

    private static double ToDouble(object? value)
    {
        if (value is double d)
            return d;
        if (value is int i)
            return i;
        if (value is float f)
            return f;
        if (value is decimal m)
            return (double)m;
        return 0;
    }
}
