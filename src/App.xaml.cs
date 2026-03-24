using System.Windows;
using ImageMagick;
using Imgo.Services;
using Imgo.ViewModels;
using Microsoft.Extensions.DependencyInjection;

namespace Imgo;

public partial class App : Application
{
    private readonly ServiceProvider _serviceProvider;

    public App()
    {
        var services = new ServiceCollection();
        ConfigureServices(services);
        _serviceProvider = services.BuildServiceProvider();
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        MagickNET.Initialize();

        // Limit Magick.NET memory to 1 GB; overflow spills to temp disk files
        ResourceLimits.Memory = 1024UL * 1024 * 1024;
        ResourceLimits.Disk = 4UL * 1024 * 1024 * 1024;

        var themeService = _serviceProvider.GetRequiredService<IThemeService>();
        themeService.LoadAndApplySavedTheme();
        themeService.StartListening();

        var mainWindow = _serviceProvider.GetRequiredService<MainWindow>();
        mainWindow.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        try
        {
            var vm = _serviceProvider.GetRequiredService<MainViewModel>();
            vm.SaveSettings();
        }
        catch { /* ignore */ }

        var themeService = _serviceProvider.GetRequiredService<IThemeService>() as IDisposable;
        themeService?.Dispose();
        _serviceProvider.Dispose();
        base.OnExit(e);
    }

    private static void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton<IThemeService, ThemeService>();
        services.AddSingleton<ISettingsPersistenceService, SettingsPersistenceService>();
        services.AddSingleton<IImageOptimizer, ImageOptimizerService>();
        services.AddSingleton<IImageConverter, ImageConverterService>();
        services.AddSingleton<IVideoOptimizer, VideoOptimizerService>();
        services.AddSingleton<IVideoConverter, VideoConverterService>();
        services.AddSingleton<PdfOptimizerService>();
        services.AddSingleton<PdfConverterService>();
        services.AddSingleton<MainViewModel>(sp =>
            new MainViewModel(
                sp.GetRequiredService<IImageOptimizer>(), 
                sp.GetRequiredService<IImageConverter>(), 
                sp.GetRequiredService<IVideoOptimizer>(), 
                sp.GetRequiredService<IVideoConverter>(), 
                sp.GetRequiredService<PdfOptimizerService>(),
                sp.GetRequiredService<PdfConverterService>(),
                sp.GetRequiredService<IThemeService>(),
                sp.GetRequiredService<ISettingsPersistenceService>()));
        services.AddSingleton<MainWindow>(sp =>
        {
            var window = new MainWindow();
            window.DataContext = sp.GetRequiredService<MainViewModel>();
            return window;
        });
    }
}
