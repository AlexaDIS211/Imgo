using System.Windows;
using System.Windows.Controls;
using Imgo.Models;
using Imgo.ViewModels;

namespace Imgo.Converters;

public sealed class SettingControlTemplateSelector : DataTemplateSelector
{
    public DataTemplate? SegmentedTwoItemTemplate { get; set; }
    public DataTemplate? SegmentedThreeItemTemplate { get; set; }
    public DataTemplate? ComboBoxTemplate { get; set; }
    public DataTemplate? SliderInputTemplate { get; set; }
    public DataTemplate? TwoInputsTemplate { get; set; }
    public DataTemplate? ToggleTemplate { get; set; }
    public DataTemplate? ColorInputTemplate { get; set; }
    public DataTemplate? TextInputTemplate { get; set; }

    public override DataTemplate? SelectTemplate(object? item, DependencyObject container)
    {
        if (item is SettingItemViewModel vm)
        {
            return vm.ControlType switch
            {
                SettingControlType.Segmented => vm.SegmentedOptions.Count == 2
                    ? SegmentedTwoItemTemplate
                    : SegmentedThreeItemTemplate,
                SettingControlType.SliderInput => SliderInputTemplate,
                SettingControlType.TwoInputs => TwoInputsTemplate,
                SettingControlType.Toggle => ToggleTemplate,
                SettingControlType.ColorInput => ColorInputTemplate,
                SettingControlType.TextInput => TextInputTemplate,
                _ => ComboBoxTemplate
            };
        }
        return ComboBoxTemplate;
    }
}
