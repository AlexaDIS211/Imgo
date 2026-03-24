using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace Imgo.Converters;

/// <summary>
/// Converts progress (0.0–1.0) to the end point of a circular arc.
/// Arc starts at 12 o'clock and goes clockwise. Used for circular progress indicator.
/// Coordinate system: 0-based, center (5.75, 5.75), radius 5.75 — fits fixed 11.5×11.5 Path.
/// </summary>
public sealed class ProgressToArcEndPointConverter : IValueConverter
{
    private const double CenterX = 5.75;
    private const double CenterY = 5.75;
    private const double Radius = 5.75;

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var progress = value switch
        {
            double d => d,
            int i => (double)i,
            _ => 0.0
        };

        progress = Math.Clamp(progress, 0, 1);

        // Angle from top (12 o'clock) clockwise: 2π * progress
        var angle = 2 * Math.PI * progress;
        var endX = CenterX + Radius * Math.Sin(angle);
        var endY = CenterY - Radius * Math.Cos(angle);

        return new Point(endX, endY);
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotImplementedException();
}
