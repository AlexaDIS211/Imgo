using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace Imgo.Converters;

/// <summary>
/// MultiValueConverter: (SelectedSegmentedOption, SegmentedOptions) -> Margin for segment slider.
/// </summary>
public sealed class SegmentOptionToMarginConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object? parameter, CultureInfo culture)
    {
        if (values is null || values.Length < 2) return new Thickness(0, 0, 0, 0);
        var selected = values[0] as string;
        var options = values[1] as ObservableCollection<string>;
        if (selected is null || options is null || options.Count == 0) return new Thickness(0, 0, 0, 0);
        var index = -1;
        for (var i = 0; i < options.Count; i++)
        {
            if (string.Equals(options[i], selected, StringComparison.OrdinalIgnoreCase)) { index = i; break; }
        }
        if (index < 0) return new Thickness(0, 0, 0, 0);
        return new Thickness(index * 84, 0, 0, 0);
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object? parameter, CultureInfo culture)
        => throw new NotImplementedException();
}
