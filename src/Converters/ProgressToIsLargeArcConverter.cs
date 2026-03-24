using System;
using System.Globalization;
using System.Windows.Data;

namespace Imgo.Converters;

/// <summary>
/// Returns true when progress >= 0.5 (arc spans more than 180°). Used for ArcSegment.IsLargeArc in circular progress.
/// </summary>
public sealed class ProgressToIsLargeArcConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var progress = value switch
        {
            double d => d,
            int i => (double)i,
            _ => 0.0
        };

        return progress >= 0.5;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotImplementedException();
}
