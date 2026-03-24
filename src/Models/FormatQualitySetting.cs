using CommunityToolkit.Mvvm.ComponentModel;

namespace Imgo.Models;

/// <summary>
/// Quality setting for a format (step 0–9 maps to 10%–95%).
/// 10% = maximum compression, 95% = minimum compression.
/// </summary>
public partial class FormatQualitySetting : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Percentage))]
    private int _step = 5;

    public string FormatName { get; }

    /// <summary>Percentage display: step 0 = 10%, step 9 = 95%. 10% = max compression, 95% = min compression.</summary>
    public int Percentage => Step == 9 ? 95 : (Step + 1) * 10;

    public FormatQualitySetting(string formatName, int step = 5)
    {
        FormatName = formatName;
        Step = step;
    }
}
