namespace Imgo.Services;

public enum AppTheme
{
    Light,
    Dark
}

public interface IThemeService
{
    AppTheme CurrentTheme { get; }

    /// <summary>User-selected mode: "Light", "Dark", or "System" (null).</summary>
    string? SelectedThemeMode { get; }

    void LoadAndApplySavedTheme();
    void ApplySystemTheme();
    void SetTheme(AppTheme? theme); // null = System
    void StartListening();
    void StopListening();
}
