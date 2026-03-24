using System.IO;
using System.Windows;
using Microsoft.Win32;

namespace Imgo.Services;

public sealed class ThemeService : IThemeService, IDisposable
{
    private const string RegistryKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    private const string RegistryValueName = "AppsUseLightTheme";
    private const string DarkThemeUri = "Themes/DarkTheme.xaml";
    private const string LightThemeUri = "Themes/LightTheme.xaml";

    private static string ThemeSettingsPath =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Imgo", "theme.txt");

    private ResourceDictionary? _currentThemeDictionary;
    private AppTheme? _manualTheme;

    public AppTheme CurrentTheme { get; private set; }

    public string? SelectedThemeMode =>
        _manualTheme switch
        {
            AppTheme.Light => "Light",
            AppTheme.Dark => "Dark",
            _ => "System"
        };

    /// <summary>Load saved theme and apply. Call at startup before ApplySystemTheme/StartListening.</summary>
    public void LoadAndApplySavedTheme()
    {
        var saved = LoadSavedTheme();
        if (saved == AppTheme.Light || saved == AppTheme.Dark)
        {
            _manualTheme = saved;
            ApplyTheme(_manualTheme.Value);
        }
        else
        {
            _manualTheme = null;
            ApplySystemTheme();
        }
    }

    private static AppTheme? LoadSavedTheme()
    {
        try
        {
            if (File.Exists(ThemeSettingsPath))
            {
                var text = File.ReadAllText(ThemeSettingsPath).Trim();
                return text switch
                {
                    "Light" => AppTheme.Light,
                    "Dark" => AppTheme.Dark,
                    _ => null // System
                };
            }
        }
        catch
        {
            // ignore
        }
        return null;
    }

    public void ApplySystemTheme()
    {
        if (_manualTheme == null)
        {
            var theme = DetectSystemTheme();
            ApplyTheme(theme);
        }
    }

    public void SetTheme(AppTheme? theme)
    {
        _manualTheme = theme;
        if (_manualTheme != null)
        {
            ApplyTheme(_manualTheme.Value);
        }
        else
        {
            ApplySystemTheme();
        }
        SaveTheme();
    }

    private static void SaveTheme(AppTheme? theme)
    {
        try
        {
            var dir = Path.GetDirectoryName(ThemeSettingsPath);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);
            var value = theme switch
            {
                AppTheme.Light => "Light",
                AppTheme.Dark => "Dark",
                _ => "System"
            };
            File.WriteAllText(ThemeSettingsPath, value);
        }
        catch
        {
            // ignore
        }
    }

    private void SaveTheme() => SaveTheme(_manualTheme);

    public void StartListening()
    {
        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
    }

    public void StopListening()
    {
        SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
    }

    public void Dispose()
    {
        StopListening();
    }

    private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category == UserPreferenceCategory.General && _manualTheme == null)
        {
            ApplySystemTheme();
        }
    }

    private void ApplyTheme(AppTheme theme)
    {
        CurrentTheme = theme;

        var mergedDictionaries = Application.Current.Resources.MergedDictionaries;

        if (_currentThemeDictionary is not null)
        {
            mergedDictionaries.Remove(_currentThemeDictionary);
        }

        _currentThemeDictionary = new ResourceDictionary
        {
            Source = new Uri(theme == AppTheme.Dark ? DarkThemeUri : LightThemeUri, UriKind.Relative)
        };

        mergedDictionaries.Insert(0, _currentThemeDictionary);
    }

    private static AppTheme DetectSystemTheme()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RegistryKeyPath);
            var value = key?.GetValue(RegistryValueName);
            if (value is int intValue)
            {
                return intValue == 0 ? AppTheme.Dark : AppTheme.Light;
            }
        }
        catch
        {
            // ignored
        }

        return AppTheme.Dark;
    }
}
