using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Imgo.Models;

namespace Imgo.ViewModels;

/// <summary>
/// View model for a single settings row (Label + optional Description + Control).
/// </summary>
public partial class SettingItemViewModel : ObservableObject
{
    [ObservableProperty]
    private string _label = string.Empty;

    [ObservableProperty]
    private string? _description;

    /// <summary>
    /// When true, bottom border is hidden (for last item in the list).
    /// </summary>
    [ObservableProperty]
    private bool _isLastItem;

    /// <summary>
    /// Type of control: Segmented or ComboBox.
    /// </summary>
    [ObservableProperty]
    private SettingControlType _controlType;

    /// <summary>
    /// Items for ComboBox control type.
    /// </summary>
    public ObservableCollection<string> ComboBoxItems { get; } = [];

    [ObservableProperty]
    private string? _selectedComboBoxItem;

    /// <summary>
    /// Width of the control (for ComboBox, etc.).
    /// </summary>
    [ObservableProperty]
    private double _controlWidth = double.NaN;

    /// <summary>
    /// Options for Segmented control type.
    /// </summary>
    public ObservableCollection<string> SegmentedOptions { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsOption1Selected))]
    [NotifyPropertyChangedFor(nameof(IsOption2Selected))]
    [NotifyPropertyChangedFor(nameof(IsOption3Selected))]
    private string? _selectedSegmentedOption;

    public bool IsOption1Selected
    {
        get => SegmentedOptions.Count > 0 && SelectedSegmentedOption == SegmentedOptions[0];
        set { if (value && SegmentedOptions.Count > 0) SelectedSegmentedOption = SegmentedOptions[0]; }
    }

    public bool IsOption2Selected
    {
        get => SegmentedOptions.Count > 1 && SelectedSegmentedOption == SegmentedOptions[1];
        set { if (value && SegmentedOptions.Count > 1) SelectedSegmentedOption = SegmentedOptions[1]; }
    }

    public bool IsOption3Selected
    {
        get => SegmentedOptions.Count > 2 && SelectedSegmentedOption == SegmentedOptions[2];
        set { if (value && SegmentedOptions.Count > 2) SelectedSegmentedOption = SegmentedOptions[2]; }
    }

    // ── SliderInput (Quality: ползунок + Input с %) ─────────────────
    [ObservableProperty]
    private double _sliderValue = 80;

    private bool _isSyncing;

    partial void OnSliderValueChanged(double value)
    {
        if (_isSyncing) return;
        
        var stringValue = Math.Round(value).ToString();
        if (InputValue != stringValue)
        {
            _isSyncing = true;
            InputValue = stringValue;
            _isSyncing = false;
        }
    }

    [ObservableProperty]
    private string _inputValue = "80";

    partial void OnInputValueChanged(string value)
    {
        if (_isSyncing) return;

        if (double.TryParse(value, out double numValue))
        {
            // Не заменяем текст пользователя мгновенно, если он вводит "1" (чтобы написать 15).
            // Но ползунок двигаем в рамки 10-95.
            double clampedValue = numValue;
            if (clampedValue < 10) clampedValue = 10;
            if (clampedValue > 95) clampedValue = 95;

            if (Math.Abs(SliderValue - clampedValue) > 0.01)
            {
                _isSyncing = true;
                SliderValue = clampedValue;
                _isSyncing = false;
            }
        }
    }

    [ObservableProperty]
    private string? _inputSuffix;

    [ObservableProperty]
    private bool _showInputSuffix;

    // ── TwoInputs (Resize: два поля + иконка + "px") ─────────────────
    [ObservableProperty]
    private string _inputValue1 = "Auto";

    [ObservableProperty]
    private string _inputValue2 = "Auto";

    // ── Toggle ─────────────────────────────────────────────────────
    [ObservableProperty]
    private bool _isToggleChecked;

    partial void OnIsToggleCheckedChanged(bool value)
    {
        ToggleChangedAction?.Invoke(value);
    }

    partial void OnSelectedSegmentedOptionChanged(string? value)
    {
        SegmentedChangedAction?.Invoke(value);
    }

    public Action<string?>? SegmentedChangedAction { get; set; }

    public Action<bool>? ToggleChangedAction { get; set; }

    // ── Enable/Disable state ──────────────────────────────────────────
    [ObservableProperty]
    private bool _isEnabled = true;

    // ── ColorInput (поле ввода hex цвета) ───────────────────────────
    // Использует InputValue.
}
