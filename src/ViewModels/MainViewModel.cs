using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FFMpegCore;
using Imgo.Models;
using Imgo.Services;

namespace Imgo.ViewModels;

public partial class MainViewModel : ObservableObject
{
    [ObservableProperty]
    private WindowState _windowState = WindowState.Normal;

    // ── Mode ──────────────────────────────────────────────────────
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsOptimizeMode))]
    [NotifyPropertyChangedFor(nameof(IsConvertMode))]
    [NotifyPropertyChangedFor(nameof(AvailableFormats))]
    [NotifyPropertyChangedFor(nameof(IsQualityVisible))]
    [NotifyPropertyChangedFor(nameof(ProcessButtonText))]
    [NotifyPropertyChangedFor(nameof(HasFiles))]
    [NotifyPropertyChangedFor(nameof(ActiveFiles))]
    private AppMode _appMode = AppMode.Optimize;

    public bool IsOptimizeMode => AppMode == AppMode.Optimize;
    public bool IsConvertMode => AppMode == AppMode.Convert;

    // ── Files ─────────────────────────────────────────────────────
    public ObservableCollection<FileItemViewModel> OptimizeFiles { get; } = [];
    public ObservableCollection<FileItemViewModel> ConvertFiles { get; } = [];

    public ObservableCollection<FileItemViewModel> ActiveFiles =>
        IsOptimizeMode ? OptimizeFiles : ConvertFiles;

    public bool HasFiles => ActiveFiles.Count > 0;

    // ── Format & Quality ──────────────────────────────────────────
    private static readonly string[] ConvertFormats =
        ["Auto", "JPEG", "PNG", "WebP", "AVIF", "HEIC", "TIFF", "BMP", "TGA", "ICO", "GIF", "APNG"];

    private static readonly string[] OptimizeFormats =
        ["Auto", "MP4", "WEBM", "MKV", "MOV", "AVI", "WMV", "FLV"];

    private static readonly HashSet<string> LossyFormats =
        ["JPEG", "WebP", "AVIF", "HEIC"];

    public string[] AvailableFormats => IsConvertMode ? ConvertFormats : OptimizeFormats;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsQualityVisible))]
    private string _selectedFormat = "Auto";

    [ObservableProperty]
    private int _quality = 80;

    public bool IsQualityVisible =>
        IsOptimizeMode || LossyFormats.Contains(SelectedFormat.ToUpperInvariant());

    public string ProcessButtonText => IsConvertMode ? "Convert" : "Optimize";

    // ── Settings ──────────────────────────────────────────────────
    [ObservableProperty]
    private bool _isSettingsOpen;

    [ObservableProperty]
    private SettingsTab _selectedSettingsTab = SettingsTab.General;

    [ObservableProperty]
    private bool _isCleanSvgEnabled;

    /// <summary>Settings items for General tab (Theme).</summary>
    public ObservableCollection<SettingItemViewModel> AppearanceSettingsItems { get; } =
    [
        CreateThemeSettingItem(isLast: true),
    ];

    // ── Images tab (5 sections) ────────────────────────────────────
    public string ImageQualitySettingsSectionTitle => "Quality";
    public ObservableCollection<SettingItemViewModel> ImageQualitySettingsItems { get; } =
        CreateImageQualitySettingsItems();

    public string ImageResizeSettingsSectionTitle => "Resize";
    public ObservableCollection<SettingItemViewModel> ImageResizeSettingsItems { get; } =
    [
        CreateImageResizeSettingItem(),
    ];

    public string ImageMetadataSettingsSectionTitle => "Metadata & Transparency";
    public ObservableCollection<SettingItemViewModel> ImageMetadataSettingsItems { get; } =
    [
        CreateRemoveMetadataSettingItem(isLast: false),
        CreateTransparencyBackgroundSettingItem(isLast: true),
    ];

    public string ImageAnimatedSettingsSectionTitle => "Animated Images";
    public ObservableCollection<SettingItemViewModel> ImageAnimatedSettingsItems { get; } =
    [
        CreateMaxFramerateSettingItem(),
    ];

    public string ImageConversionDefaultsSectionTitle => "Conversion Defaults";
    public ObservableCollection<SettingItemViewModel> ImageConversionDefaultsItems { get; } =
    [
        CreateRasterDefaultSettingItem(isLast: false),
        CreateRawPsdDefaultSettingItem(isLast: false),
        CreateVectorSvgDefaultSettingItem(isLast: true),
    ];

    // ── Video tab (4 sections) ─────────────────────────────────────
    public string VideoQualitySettingsSectionTitle => "Quality";
    public ObservableCollection<SettingItemViewModel> VideoQualitySettingsItems { get; } =
    [
        CreateVideoQualitySettingItem(isLast: false),
        CreateVideoCompressionEffortSettingItem(isLast: false),
        CreateVideoRemoveMetadataSettingItem(isLast: true),
    ];

    public string VideoResolutionSettingsSectionTitle => "Resolution & Framerate";
    public ObservableCollection<SettingItemViewModel> VideoResolutionSettingsItems { get; } =
    [
        CreateVideoMaxResolutionSettingItem(isLast: false),
        CreateVideoFramerateSettingItem(isLast: true),
    ];

    public string VideoAudioSettingsSectionTitle => "Audio";
    public ObservableCollection<SettingItemViewModel> VideoAudioSettingsItems { get; } = CreateVideoAudioSettingsItems();

    private static ObservableCollection<SettingItemViewModel> CreateVideoAudioSettingsItems()
    {
        var removeAudio = CreateVideoRemoveAudioSettingItem(isLast: false);
        var audioBitrate = CreateVideoAudioBitrateSettingItem(isLast: true);

        // Link the toggle to disable the bitrate combobox when audio is stripped
        removeAudio.ToggleChangedAction = isChecked =>
        {
            audioBitrate.IsEnabled = !isChecked;
        };
        // Initialize state
        audioBitrate.IsEnabled = !removeAudio.IsToggleChecked;

        return [removeAudio, audioBitrate];
    }

    public string VideoConversionDefaultsSectionTitle => "Conversion Defaults";
    public ObservableCollection<SettingItemViewModel> VideoConversionDefaultsItems { get; } =
    [
        CreateVideoDefaultFormatSettingItem(isLast: true),
    ];

    public string DocumentsPdfSettingsSectionTitle => "PDF";
    public ObservableCollection<SettingItemViewModel> DocumentsPdfSettingsItems { get; } =
    [
        CreateDocumentsEmbeddedImageQualitySettingItem(isLast: false),
        CreateDocumentsMaxImageDpiSettingItem(isLast: false),
        CreateDocumentsRemoveMetadataSettingItem(isLast: true),
    ];

    public string DocumentsConversionDefaultsSectionTitle => "Conversion Defaults";
    public ObservableCollection<SettingItemViewModel> DocumentsConversionDefaultsItems { get; } =
    [
        CreateDocumentsPdfToImageSettingItem(isLast: true),
    ];

    private static ObservableCollection<SettingItemViewModel> CreateImageQualitySettingsItems()
    {
        // Defaults minimize quality loss (95% for most formats)
        var formatsWithDefaultQuality = new (string Name, int DefaultPct)[]
        {
            ("JPEG", 95),
            ("WebP", 95),
            ("AVIF", 90),
            ("PNG", 95),
            ("GIF", 95),
            ("APNG", 95),
            ("HEIC", 95),
            ("TIFF", 95),
            ("BMP", 95),
            ("TGA", 95),
            ("ICO", 95),
        };
        var list = new ObservableCollection<SettingItemViewModel>();
        for (var i = 0; i < formatsWithDefaultQuality.Length; i++)
        {
            var (name, pct) = formatsWithDefaultQuality[i];
            var isAvif = string.Equals(name, "AVIF", StringComparison.OrdinalIgnoreCase);
            var pctStr = pct.ToString();
            var item = new SettingItemViewModel
            {
                Label = name,
                Description = isAvif ? "AVIF compresses more aggressively. 65 ≈ JPEG 80" : null,
                ControlType = SettingControlType.SliderInput,
                IsLastItem = i == formatsWithDefaultQuality.Length - 1,
                SliderValue = pct,
                InputValue = pctStr,
                InputSuffix = "%",
                ShowInputSuffix = true,
            };
            list.Add(item);
        }
        return list;
    }

    private static SettingItemViewModel CreateImageResizeSettingItem()
    {
        return new SettingItemViewModel
        {
            Label = "Max Height",
            Description = "Leave empty to keep original size",
            ControlType = SettingControlType.TextInput,
            IsLastItem = true,
            InputValue = "Auto",
            InputSuffix = "H",
            ShowInputSuffix = true
        };
    }

    private static SettingItemViewModel CreateRemoveMetadataSettingItem(bool isLast)
    {
        return new SettingItemViewModel
        {
            Label = "Remove EXIF & Metadata",
            Description = "Strips camera info, GPS, profiles",
            ControlType = SettingControlType.Toggle,
            IsLastItem = isLast,
        };
    }

    private static SettingItemViewModel CreateTransparencyBackgroundSettingItem(bool isLast)
    {
        return new SettingItemViewModel
        {
            Label = "Transparency Background",
            Description = "Used when converting to formats without alpha",
            ControlType = SettingControlType.ColorInput,
            IsLastItem = isLast,
            InputValue = "#FFFFFF",
        };
    }

    private static SettingItemViewModel CreateMaxFramerateSettingItem()
    {
        var item = new SettingItemViewModel
        {
            Label = "Max Framerate",
            Description = "Lower FPS = much smaller GIF/APNG files",
            ControlType = SettingControlType.ComboBox,
            ControlWidth = 100,
            IsLastItem = true,
        };
        item.ComboBoxItems.Add("Original");
        for (var fps = 10; fps <= 60; fps += 5)
            item.ComboBoxItems.Add($"{fps} FPS");
        item.SelectedComboBoxItem = "Original";
        return item;
    }

    private static readonly string[] ConversionFormatOptions =
        ["WebP", "PNG", "JPEG", "AVIF", "GIF", "HEIC", "TIFF", "BMP", "TGA", "ICO", "APNG"];

    private static SettingItemViewModel CreateRasterDefaultSettingItem(bool isLast)
    {
        var item = new SettingItemViewModel
        {
            Label = "Raster Images",
            Description = "Default target for PNG, JPEG, BMP, TIFF…",
            ControlType = SettingControlType.ComboBox,
            ControlWidth = 120,
            IsLastItem = isLast,
        };
        foreach (var f in ConversionFormatOptions) item.ComboBoxItems.Add(f);
        item.SelectedComboBoxItem = "WebP";
        return item;
    }

    private static SettingItemViewModel CreateRawPsdDefaultSettingItem(bool isLast)
    {
        var item = new SettingItemViewModel
        {
            Label = "RAW / PSD",
            Description = "Default target for camera RAW and Photoshop files",
            ControlType = SettingControlType.ComboBox,
            ControlWidth = 120,
            IsLastItem = isLast,
        };
        foreach (var f in ConversionFormatOptions) item.ComboBoxItems.Add(f);
        item.SelectedComboBoxItem = "WebP";
        return item;
    }

    private static SettingItemViewModel CreateVectorSvgDefaultSettingItem(bool isLast)
    {
        var item = new SettingItemViewModel
        {
            Label = "Vector / SVG",
            Description = "Default target when converting SVG to raster",
            ControlType = SettingControlType.ComboBox,
            ControlWidth = 120,
            IsLastItem = isLast,
        };
        foreach (var f in ConversionFormatOptions) item.ComboBoxItems.Add(f);
        item.SelectedComboBoxItem = "WebP";
        return item;
    }

    // ── Video Settings Builders ─────────────────────────────────────

    private static SettingItemViewModel CreateVideoQualitySettingItem(bool isLast)
    {
        return new SettingItemViewModel
        {
            Label = "Video quality",
            Description = "Higher = better quality, larger file",
            ControlType = SettingControlType.SliderInput,
            IsLastItem = isLast,
            SliderValue = 95,
            InputValue = "95",
            InputSuffix = "%",
            ShowInputSuffix = true,
        };
    }

    private static SettingItemViewModel CreateVideoCompressionEffortSettingItem(bool isLast)
    {
        var item = new SettingItemViewModel
        {
            Label = "Compression Effort",
            Description = "Slower encoding = smaller file size",
            ControlType = SettingControlType.ComboBox,
            ControlWidth = 120,
            IsLastItem = isLast,
        };
        item.ComboBoxItems.Add("Fast");
        item.ComboBoxItems.Add("Balanced");
        item.ComboBoxItems.Add("Thorough");
        item.ComboBoxItems.Add("Maximum");
        item.SelectedComboBoxItem = "Maximum";
        return item;
    }

    private static SettingItemViewModel CreateVideoRemoveMetadataSettingItem(bool isLast)
    {
        return new SettingItemViewModel
        {
            Label = "Remove Metadata",
            ControlType = SettingControlType.Toggle,
            IsLastItem = isLast,
        };
    }

    private static SettingItemViewModel CreateVideoMaxResolutionSettingItem(bool isLast)
    {
        var item = new SettingItemViewModel
        {
            Label = "Max Resolution",
            ControlType = SettingControlType.ComboBox,
            ControlWidth = 120,
            IsLastItem = isLast,
        };
        item.ComboBoxItems.Add("Original");
        item.ComboBoxItems.Add("4K");
        item.ComboBoxItems.Add("1080p");
        item.ComboBoxItems.Add("720p");
        item.ComboBoxItems.Add("480p");
        item.SelectedComboBoxItem = "Original";
        return item;
    }

    private static SettingItemViewModel CreateVideoFramerateSettingItem(bool isLast)
    {
        var item = new SettingItemViewModel
        {
            Label = "Framerate",
            ControlType = SettingControlType.ComboBox,
            ControlWidth = 120,
            IsLastItem = isLast,
        };
        item.ComboBoxItems.Add("Original");
        item.ComboBoxItems.Add("24 fps");
        item.ComboBoxItems.Add("30 fps");
        item.ComboBoxItems.Add("60 fps");
        item.SelectedComboBoxItem = "Original";
        return item;
    }

    private static SettingItemViewModel CreateVideoRemoveAudioSettingItem(bool isLast)
    {
        return new SettingItemViewModel
        {
            Label = "Remove Audio Track",
            Description = "Strip audio stream to save space",
            ControlType = SettingControlType.Toggle,
            IsLastItem = isLast,
        };
    }

    private static SettingItemViewModel CreateVideoAudioBitrateSettingItem(bool isLast)
    {
        var item = new SettingItemViewModel
        {
            Label = "Audio Bitrate",
            ControlType = SettingControlType.ComboBox,
            ControlWidth = 120,
            IsLastItem = isLast,
        };
        item.ComboBoxItems.Add("Original");
        item.ComboBoxItems.Add("64 kbps");
        item.ComboBoxItems.Add("128 kbps");
        item.ComboBoxItems.Add("192 kbps");
        item.ComboBoxItems.Add("320 kbps");
        item.SelectedComboBoxItem = "Original";
        return item;
    }

    private static readonly string[] VideoConversionFormatOptions =
        ["MP4", "WEBM", "MKV", "MOV", "AVI", "GIF"];

    private static SettingItemViewModel CreateVideoDefaultFormatSettingItem(bool isLast)
    {
        var item = new SettingItemViewModel
        {
            Label = "Default Video Format",
            Description = "Target format when converting video files",
            ControlType = SettingControlType.ComboBox,
            ControlWidth = 120,
            IsLastItem = isLast,
        };
        foreach (var f in VideoConversionFormatOptions) item.ComboBoxItems.Add(f);
        item.SelectedComboBoxItem = "MP4";
        return item;
    }

    private static SettingItemViewModel CreateDocumentsEmbeddedImageQualitySettingItem(bool isLast)
    {
        return new SettingItemViewModel
        {
            Label = "Embedded Image Quality",
            Description = "Recompresses Raster Images Inside PDFs",
            ControlType = SettingControlType.SliderInput,
            SliderValue = 95,
            InputValue = "95",
            InputSuffix = "%",
            ShowInputSuffix = true,
            IsLastItem = isLast,
        };
    }

    private static SettingItemViewModel CreateDocumentsMaxImageDpiSettingItem(bool isLast)
    {
        var item = new SettingItemViewModel
        {
            Label = "Max Image DPI",
            Description = "Downscales Heavy Scans and Embedded Photos",
            ControlType = SettingControlType.ComboBox,
            ControlWidth = 120,
            IsLastItem = isLast,
        };
        item.ComboBoxItems.Add("Original");
        item.ComboBoxItems.Add("300 DPI");
        item.ComboBoxItems.Add("150 DPI");
        item.ComboBoxItems.Add("72 DPI");
        item.SelectedComboBoxItem = "Original";
        return item;
    }

    private static SettingItemViewModel CreateDocumentsRemoveMetadataSettingItem(bool isLast)
    {
        return new SettingItemViewModel
        {
            Label = "Remove Bookmarks & Metadata",
            ControlType = SettingControlType.Toggle,
            IsLastItem = isLast,
        };
    }

    private static readonly string[] DocumentRasterFormatOptions =
        ["WebP", "PNG", "JPEG", "AVIF", "TIFF", "BMP", "TGA", "ICO"];

    private static SettingItemViewModel CreateDocumentsPdfToImageSettingItem(bool isLast)
    {
        var item = new SettingItemViewModel
        {
            Label = "PDF to Image",
            Description = "Default Raster Format when Extracting Pages",
            ControlType = SettingControlType.ComboBox,
            ControlWidth = 120,
            IsLastItem = isLast,
        };
        foreach (var f in DocumentRasterFormatOptions) item.ComboBoxItems.Add(f);
        item.SelectedComboBoxItem = "JPEG";
        return item;
    }

    private static SettingItemViewModel CreateThemeSettingItem(bool isLast)
    {
        var item = new SettingItemViewModel
        {
            Label = "Theme",
            ControlType = SettingControlType.Segmented,
            IsLastItem = isLast,
        };
        item.SegmentedOptions.Add("Light");
        item.SegmentedOptions.Add("Dark");
        item.SegmentedOptions.Add("System");
        item.SelectedSegmentedOption = "System";
        return item;
    }

    public ObservableCollection<FormatQualitySetting> FormatQualitySettings { get; } =
    [
        new FormatQualitySetting("JPEG"),
        new FormatQualitySetting("WebP"),
        new FormatQualitySetting("AVIF"),
        new FormatQualitySetting("PNG"),
        new FormatQualitySetting("GIF"),
        new FormatQualitySetting("APNG"),
        new FormatQualitySetting("HEIC"),
        new FormatQualitySetting("TIFF"),
        new FormatQualitySetting("BMP"),
        new FormatQualitySetting("TGA"),
        new FormatQualitySetting("ICO"),
        new FormatQualitySetting("PDF"),
        new FormatQualitySetting("Video"),
    ];

    [RelayCommand]
    private void ToggleSettings()
    {
        IsSettingsOpen = !IsSettingsOpen;
    }

    [RelayCommand]
    private void ResetToDefaults()
    {
        // Image Quality (minimize quality loss)
        var imageQualityDefaults = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            ["JPEG"] = 95, ["WebP"] = 95, ["AVIF"] = 90, ["PNG"] = 95, ["GIF"] = 95,
            ["APNG"] = 95, ["HEIC"] = 95, ["TIFF"] = 95, ["BMP"] = 95, ["TGA"] = 95, ["ICO"] = 95
        };
        foreach (var item in ImageQualitySettingsItems)
        {
            if (imageQualityDefaults.TryGetValue(item.Label, out var pct))
            {
                item.SliderValue = pct;
                item.InputValue = pct.ToString();
            }
        }

        ApplyDefault(ImageResizeSettingsItems, "Max Height", i => { i.InputValue = "Auto"; });
        ApplyDefault(ImageMetadataSettingsItems, "Remove EXIF & Metadata", i => { i.IsToggleChecked = false; });
        ApplyDefault(ImageMetadataSettingsItems, "Transparency Background", i => { i.InputValue = "#FFFFFF"; });
        ApplyDefault(ImageAnimatedSettingsItems, "Max Framerate", i => { i.SelectedComboBoxItem = "Original"; });
        ApplyDefault(ImageConversionDefaultsItems, "Raster Images", i => { i.SelectedComboBoxItem = "WebP"; });
        ApplyDefault(ImageConversionDefaultsItems, "RAW / PSD", i => { i.SelectedComboBoxItem = "WebP"; });
        ApplyDefault(ImageConversionDefaultsItems, "Vector / SVG", i => { i.SelectedComboBoxItem = "WebP"; });

        ApplyDefault(VideoQualitySettingsItems, "Video quality", i => { i.SliderValue = 95; i.InputValue = "95"; });
        ApplyDefault(VideoQualitySettingsItems, "Compression Effort", i => { i.SelectedComboBoxItem = "Maximum"; });
        ApplyDefault(VideoQualitySettingsItems, "Remove Metadata", i => { i.IsToggleChecked = false; });
        ApplyDefault(VideoResolutionSettingsItems, "Max Resolution", i => { i.SelectedComboBoxItem = "Original"; });
        ApplyDefault(VideoResolutionSettingsItems, "Framerate", i => { i.SelectedComboBoxItem = "Original"; });
        ApplyDefault(VideoAudioSettingsItems, "Remove Audio Track", i => { i.IsToggleChecked = false; });
        ApplyDefault(VideoAudioSettingsItems, "Audio Bitrate", i => { i.SelectedComboBoxItem = "Original"; });
        ApplyDefault(VideoConversionDefaultsItems, "Default Video Format", i => { i.SelectedComboBoxItem = "MP4"; });

        ApplyDefault(DocumentsPdfSettingsItems, "Embedded Image Quality", i => { i.SliderValue = 95; i.InputValue = "95"; });
        ApplyDefault(DocumentsPdfSettingsItems, "Max Image DPI", i => { i.SelectedComboBoxItem = "Original"; });
        ApplyDefault(DocumentsPdfSettingsItems, "Remove Bookmarks & Metadata", i => { i.IsToggleChecked = false; });
        ApplyDefault(DocumentsConversionDefaultsItems, "PDF to Image", i => { i.SelectedComboBoxItem = "JPEG"; });

        // Theme: default is System
        var themeItem = AppearanceSettingsItems.FirstOrDefault(i => i.Label == "Theme");
        if (themeItem != null)
        {
            themeItem.SelectedSegmentedOption = "System";
            _themeService.SetTheme(null); // System
        }

        // Re-apply Audio Bitrate enabled state (Remove Audio = false → bitrate enabled)
        var removeAudio = VideoAudioSettingsItems.FirstOrDefault(x => x.Label == "Remove Audio Track");
        var audioBitrate = VideoAudioSettingsItems.FirstOrDefault(x => x.Label == "Audio Bitrate");
        if (removeAudio != null && audioBitrate != null)
            audioBitrate.IsEnabled = !removeAudio.IsToggleChecked;
    }

    private static void ApplyDefault(ObservableCollection<SettingItemViewModel> items, string label,
        Action<SettingItemViewModel> apply)
    {
        var item = items.FirstOrDefault(i => i.Label == label);
        if (item != null) apply(item);
    }

    private static readonly HashSet<string> VideoFormats =
        ["MP4", "WEBM", "MKV", "MOV", "AVI", "WMV", "FLV"];

    private readonly IImageOptimizer _imageOptimizer;
    private readonly IImageConverter _imageConverter;
    private readonly IVideoOptimizer _videoOptimizer;
    private readonly IVideoConverter _videoConverter;
    private readonly PdfOptimizerService _pdfOptimizer;
    private readonly PdfConverterService _pdfConverter;
    private readonly IThemeService _themeService;
    private readonly ISettingsPersistenceService _settingsPersistence;
    private bool _isOptimizing;
    private readonly Dictionary<FileItemViewModel, CancellationTokenSource> _fileCancellation = new();

    // ── Constructor ───────────────────────────────────────────────
    public MainViewModel(
        IImageOptimizer imageOptimizer, 
        IImageConverter imageConverter, 
        IVideoOptimizer videoOptimizer, 
        IVideoConverter videoConverter,
        PdfOptimizerService pdfOptimizer,
        PdfConverterService pdfConverter,
        IThemeService themeService,
        ISettingsPersistenceService settingsPersistence)
    {
        _imageOptimizer = imageOptimizer;
        _imageConverter = imageConverter;
        _videoOptimizer = videoOptimizer;
        _videoConverter = videoConverter;
        _pdfOptimizer = pdfOptimizer;
        _pdfConverter = pdfConverter;
        _themeService = themeService;
        _settingsPersistence = settingsPersistence;

        // Initialize Theme switching logic
        var themeItem = AppearanceSettingsItems.FirstOrDefault(i => i.Label == "Theme");
        if (themeItem != null)
        {
            themeItem.SegmentedChangedAction = theme =>
            {
                if (theme == "Light") _themeService.SetTheme(AppTheme.Light);
                else if (theme == "Dark") _themeService.SetTheme(AppTheme.Dark);
                else _themeService.SetTheme(null); // System
            };
            themeItem.SelectedSegmentedOption = _themeService.SelectedThemeMode ?? "System";
        }
        OptimizeFiles.CollectionChanged += (_, _) =>
        {
            if (IsOptimizeMode)
            {
                OnPropertyChanged(nameof(HasFiles));
                ProcessCommand.NotifyCanExecuteChanged();
            }
        };
        ConvertFiles.CollectionChanged += (_, _) =>
        {
            if (IsConvertMode)
            {
                OnPropertyChanged(nameof(HasFiles));
                ProcessCommand.NotifyCanExecuteChanged();
            }
        };

        LoadSettings();
    }

    /// <summary>Exports all settings to a DTO for persistence. Called on app exit.</summary>
    public void SaveSettings()
    {
        var dto = ExportSettings();
        _settingsPersistence.Save(dto);
    }

    private PersistedSettings ExportSettings()
    {
        var dto = new PersistedSettings();
        ExportSection(dto, "ImageQuality", ImageQualitySettingsItems);
        ExportSection(dto, "ImageResize", ImageResizeSettingsItems);
        ExportSection(dto, "ImageMetadata", ImageMetadataSettingsItems);
        ExportSection(dto, "ImageAnimated", ImageAnimatedSettingsItems);
        ExportSection(dto, "ImageConversionDefaults", ImageConversionDefaultsItems);
        ExportSection(dto, "VideoQuality", VideoQualitySettingsItems);
        ExportSection(dto, "VideoResolution", VideoResolutionSettingsItems);
        ExportSection(dto, "VideoAudio", VideoAudioSettingsItems);
        ExportSection(dto, "VideoConversionDefaults", VideoConversionDefaultsItems);
        ExportSection(dto, "DocumentsPdf", DocumentsPdfSettingsItems);
        ExportSection(dto, "DocumentsConversionDefaults", DocumentsConversionDefaultsItems);
        return dto;
    }

    private static void ExportSection(PersistedSettings dto, string section,
        ObservableCollection<SettingItemViewModel> items)
    {
        foreach (var item in items)
        {
            var key = $"{section}_{item.Label}";
            var val = GetValueForPersistence(item);
            if (val != null)
                dto.Values[key] = val;
        }
    }

    private static string? GetValueForPersistence(SettingItemViewModel item)
    {
        return item.ControlType switch
        {
            SettingControlType.SliderInput => item.SliderValue.ToString(System.Globalization.CultureInfo.InvariantCulture),
            SettingControlType.ComboBox => item.SelectedComboBoxItem,
            SettingControlType.Toggle => item.IsToggleChecked.ToString(),
            SettingControlType.TextInput or SettingControlType.ColorInput => item.InputValue,
            SettingControlType.TwoInputs => $"({item.InputValue1}|{item.InputValue2})",
            SettingControlType.Segmented => item.SelectedSegmentedOption,
            _ => null
        };
    }

    private void LoadSettings()
    {
        var dto = _settingsPersistence.Load();
        if (dto.Values.Count == 0) return;

        ImportSection(dto, "ImageQuality", ImageQualitySettingsItems);
        ImportSection(dto, "ImageResize", ImageResizeSettingsItems);
        ImportSection(dto, "ImageMetadata", ImageMetadataSettingsItems);
        ImportSection(dto, "ImageAnimated", ImageAnimatedSettingsItems);
        ImportSection(dto, "ImageConversionDefaults", ImageConversionDefaultsItems);
        ImportSection(dto, "VideoQuality", VideoQualitySettingsItems);
        ImportSection(dto, "VideoResolution", VideoResolutionSettingsItems);
        ImportSection(dto, "VideoAudio", VideoAudioSettingsItems);
        ImportSection(dto, "VideoConversionDefaults", VideoConversionDefaultsItems);
        ImportSection(dto, "DocumentsPdf", DocumentsPdfSettingsItems);
        ImportSection(dto, "DocumentsConversionDefaults", DocumentsConversionDefaultsItems);

        // Re-apply VideoAudio toggle state so Audio Bitrate IsEnabled is correct
        var removeAudio = VideoAudioSettingsItems.FirstOrDefault(i => i.Label == "Remove Audio Track");
        var audioBitrate = VideoAudioSettingsItems.FirstOrDefault(i => i.Label == "Audio Bitrate");
        if (removeAudio != null && audioBitrate != null)
            audioBitrate.IsEnabled = !removeAudio.IsToggleChecked;
    }

    private static void ImportSection(PersistedSettings dto, string section,
        ObservableCollection<SettingItemViewModel> items)
    {
        foreach (var item in items)
        {
            var key = $"{section}_{item.Label}";
            if (dto.Values.TryGetValue(key, out var val) && !string.IsNullOrEmpty(val))
                ApplyValueFromPersistence(item, val);
        }
    }

    private static void ApplyValueFromPersistence(SettingItemViewModel item, string val)
    {
        switch (item.ControlType)
        {
            case SettingControlType.SliderInput:
                if (double.TryParse(val, System.Globalization.NumberStyles.Any,
                    System.Globalization.CultureInfo.InvariantCulture, out var d))
                {
                    item.SliderValue = Math.Clamp(d, 10, 95);
                    item.InputValue = Math.Round(d).ToString();
                }
                break;
            case SettingControlType.ComboBox:
                if (item.ComboBoxItems.Contains(val))
                    item.SelectedComboBoxItem = val;
                break;
            case SettingControlType.Toggle:
                if (bool.TryParse(val, out var b))
                    item.IsToggleChecked = b;
                break;
            case SettingControlType.TextInput:
            case SettingControlType.ColorInput:
                item.InputValue = val;
                break;
            case SettingControlType.TwoInputs:
                if (val.StartsWith("(", StringComparison.Ordinal) && val.Contains('|') && val.EndsWith(")", StringComparison.Ordinal))
                {
                    var inner = val[1..^1].Split('|');
                    if (inner.Length >= 1) item.InputValue1 = inner[0];
                    if (inner.Length >= 2) item.InputValue2 = inner[1];
                }
                break;
            case SettingControlType.Segmented:
                if (item.SegmentedOptions.Contains(val))
                    item.SelectedSegmentedOption = val;
                break;
        }
    }

    partial void OnSelectedSettingsTabChanged(SettingsTab value)
    {
        if (value == SettingsTab.General)
            DeferredSyncThemeSelection();
    }

    partial void OnIsSettingsOpenChanged(bool value)
    {
        if (value)
            DeferredSyncThemeSelection();
    }

    /// <summary>Синхронизирует UI выбора темы после отрисовки, чтобы перезаписать дефолтное состояние RadioButton.</summary>
    private void DeferredSyncThemeSelection()
    {
        var app = System.Windows.Application.Current;
        if (app == null) return;
        // Два прохода: Loaded — после построения визуала, ApplicationIdle — после полной отрисовки
        app.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, (Action)SyncThemeSelectionFromService);
        app.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, (Action)SyncThemeSelectionFromService);
    }

    private void SyncThemeSelectionFromService()
    {
        var themeItem = AppearanceSettingsItems.FirstOrDefault(i => i.Label == "Theme");
        var mode = _themeService.SelectedThemeMode ?? "System";
        if (themeItem != null && themeItem.SelectedSegmentedOption != mode)
            themeItem.SelectedSegmentedOption = mode;
    }

    // ── Mode switching ────────────────────────────────────────────
    partial void OnAppModeChanged(AppMode value)
    {
        SelectedFormat = "Auto";
        OnPropertyChanged(nameof(HasFiles));
        ProcessCommand.NotifyCanExecuteChanged();
    }

    partial void OnSelectedFormatChanged(string value)
    {
        if (IsConvertMode && !string.IsNullOrEmpty(value))
        {
            foreach (var file in ConvertFiles)
            {
                var matchingFormat = file.AvailableTargetFormats.FirstOrDefault(f => 
                    string.Equals(f, value, StringComparison.OrdinalIgnoreCase));
                if (matchingFormat != null)
                {
                    file.TargetFormat = matchingFormat;
                }
            }
        }

        OnPropertyChanged(nameof(IsQualityVisible));
    }

    // ── Commands ──────────────────────────────────────────────────

    private const string SupportedFilesFilter =
        "Поддерживаемые форматы (*.jpg;*.jpeg;*.png;*.webp;*.avif;*.heic;*.tiff;*.tif;*.bmp;*.tga;*.ico;*.cur;*.gif;*.apng;*.psd;*.cr2;*.nef;*.arw;*.dng;*.svg;*.pdf;*.mp4;*.webm;*.mkv;*.mov;*.avi)|*.jpg;*.jpeg;*.png;*.webp;*.avif;*.heic;*.tiff;*.tif;*.bmp;*.tga;*.ico;*.cur;*.gif;*.apng;*.psd;*.cr2;*.nef;*.arw;*.dng;*.svg;*.pdf;*.mp4;*.webm;*.mkv;*.mov;*.avi";

    [RelayCommand]
    private void AddFilesViaDialog()
    {
        var dialog = new OpenFileDialog
        {
            Filter = SupportedFilesFilter,
            Multiselect = true,
            Title = "Выберите файлы"
        };

        if (dialog.ShowDialog() != true)
            return;

        AddFiles(dialog.FileNames);
    }

    [RelayCommand]
    private void AddFiles(string[] filePaths)
    {
        foreach (var filePath in filePaths)
        {
            if (!File.Exists(filePath))
                continue;

            var fileInfo = new FileInfo(filePath);
            var mediaFile = new MediaFile
            {
                FilePath = filePath,
                FileName = fileInfo.Name,
                FileSize = fileInfo.Length
            };

            var fileItem = new FileItemViewModel(mediaFile);

            if (IsConvertMode)
            {
                fileItem.Status = FileProcessingStatus.Pending;
                
                string target;
                if (string.Equals(SelectedFormat, "Auto", StringComparison.OrdinalIgnoreCase))
                {
                    target = GetDefaultConversionFormat(fileItem.SourceFormat);
                }
                else
                {
                    target = SelectedFormat;
                }

                // Ensure it's in the allowed list for this file
                var finalTarget = fileItem.AvailableTargetFormats.FirstOrDefault(f => 
                    string.Equals(f, target, StringComparison.OrdinalIgnoreCase)) 
                    ?? (fileItem.AvailableTargetFormats.Count > 0 ? fileItem.AvailableTargetFormats[0] : "");

                AppLogger.Info($"[MainViewModel] Adding file for conversion: {fileItem.FileName} | Source={fileItem.SourceFormat} | Selection={SelectedFormat} | TargetSet={finalTarget}");
                fileItem.TargetFormat = finalTarget;
            }

            ActiveFiles.Add(fileItem);

            _ = LoadThumbnailAsync(fileItem);
        }

        // Optimize mode: старт оптимизации сразу после добавления (без кнопки)
        if (IsOptimizeMode && OptimizeFiles.Count > 0 && !_isOptimizing)
        {
            _ = ProcessAsync();
        }
    }

    [RelayCommand]
    private void CancelFile(FileItemViewModel? file)
    {
        if (file is null)
        {
            AppLogger.Info("[MainViewModel] CancelFile called with null file");
            return;
        }

        AppLogger.Info($"[MainViewModel] CancelFile requested for: {file.FileName} | Status={file.Status}");

        lock (_fileCancellation)
        {
            if (_fileCancellation.TryGetValue(file, out var cts))
            {
                AppLogger.Info($"[MainViewModel] CancellationTokenSource found for: {file.FileName}, sending Cancel()");
                try
                {
                    cts.Cancel();
                }
                catch (ObjectDisposedException)
                {
                    AppLogger.Info($"[MainViewModel] CTS already disposed for: {file.FileName}");
                }
            }
            else
            {
                AppLogger.Info($"[MainViewModel] No CTS found for: {file.FileName} (maybe already finished)");
            }
        }
    }

    [RelayCommand(CanExecute = nameof(HasFiles))]
    private async Task ProcessAsync()
    {
        if (IsConvertMode)
        {
            if (_isOptimizing)
                return;

            _isOptimizing = true;
            try
            {
                var filesToProcess = ConvertFiles
                    .Where(f => f.Status == FileProcessingStatus.Pending || f.Status == FileProcessingStatus.Error)
                    .ToList();

                foreach (var file in filesToProcess)
                {
                    file.Progress = 0;
                    file.DisplayedProgress = 0;
                    file.Status = FileProcessingStatus.Loading;
                    var progress = new Progress<double>(value => file.Progress = value);
                    var quality = GetQualityForFormat(file.TargetFormat);
                    using var cts = new CancellationTokenSource();
                    lock (_fileCancellation) { _fileCancellation[file] = cts; }
                    try
                    {
                        Task<ProcessingResult> resultTask;
                        if (_videoConverter.CanRead(file.MediaFile.FilePath))
                        {
                            var settings = new ConversionSettings 
                            { 
                                TargetFormat = file.TargetFormat, 
                                Quality = quality 
                            };
                            resultTask = _videoConverter.ConvertAsync(file.MediaFile.FilePath, file.TargetFormat, settings, progress, cts.Token);
                        }
                        else if (_imageConverter.CanRead(file.MediaFile.FilePath))
                        {
                            var imageSettings = GetImageSettings(file.TargetFormat);
                            resultTask = _imageConverter.ConvertAsync(file.MediaFile.FilePath, file.TargetFormat, imageSettings, progress, cts.Token);
                        }
                        else if (_pdfConverter.CanRead(file.MediaFile.FilePath))
                        {
                            var pdfSettings = GetPdfSettings();
                            resultTask = _pdfConverter.ConvertAsync(file.MediaFile.FilePath, file.TargetFormat, pdfSettings, progress, cts.Token);
                        }
                        else
                        {
                            file.ErrorMessage = "Format not supported for conversion.";
                            file.Status = FileProcessingStatus.Error;
                            continue;
                        }

                        var result = await resultTask;

                        if (result.Success)
                        {
                            // PDF conversion can produce multiple files → don't store output for OpenInExplorer
                            var outputPath = file.SourceFormat.Equals("PDF", StringComparison.OrdinalIgnoreCase) ? null : result.OutputPath;
                            file.SetOptimizationResult(result.OutputSizeBytes, outputPath);
                            file.Status = FileProcessingStatus.Success;
                        }
                        else
                        {
                            file.ErrorMessage = result.ErrorMessage;
                            file.Status = FileProcessingStatus.Error;
                        }
                    }
                    catch (OperationCanceledException)
                    {
                        file.ErrorMessage = "Cancelled";
                        file.Status = FileProcessingStatus.Error;
                    }
                    finally
                    {
                        lock (_fileCancellation) { _fileCancellation.Remove(file); }
                    }
                }
            }
            finally
            {
                _isOptimizing = false;
            }
            return;
        }

        if (_isOptimizing)
            return;

        _isOptimizing = true;
        try
        {
            // Только файлы, которые ещё не обработаны (Status = Loading у новых)
            var filesToProcess = OptimizeFiles
                .Where(f => f.Status == FileProcessingStatus.Loading)
                .ToList();

            // Обработка по одному — проще отладка, достаточно быстро даже при десятке файлов
            foreach (var file in filesToProcess)
            {
                file.Progress = 0;
                file.DisplayedProgress = 0;
                var progress = new Progress<double>(value => file.Progress = value);
                var quality = GetQualityForFormat(file.SourceFormat);
                var ext = file.SourceFormat.ToUpperInvariant().TrimStart('.');
                using var cts = new CancellationTokenSource();
                lock (_fileCancellation) { _fileCancellation[file] = cts; }
                try
                {
                    Task<ProcessingResult> resultTask;
                    if (ext == "PDF")
                    {
                        var pdfSettings = GetPdfSettings();
                        AppLogger.Info($"[MainViewModel] PDF optimize: {file.MediaFile.FilePath} | quality={pdfSettings.ImageQuality}% | DPI={pdfSettings.MaxDpi?.ToString() ?? "Original"}");
                        resultTask = _pdfOptimizer.OptimizeAsync(file.MediaFile.FilePath, pdfSettings, progress, cts.Token);
                    }
                    else if (VideoFormats.Contains(ext))
                    {
                        var videoSettings = GetVideoSettings();
                        AppLogger.Info($"[MainViewModel] Video optimize: {file.MediaFile.FilePath} | format={ext} | quality={videoSettings.Quality}% | preset={videoSettings.CompressionPreset}");
                        resultTask = _videoOptimizer.OptimizeAsync(file.MediaFile.FilePath, videoSettings, progress, cts.Token);
                    }
                    else if (ext is "GIF" or "APNG")
                    {
                        var videoSettings = GetVideoSettings();
                        var imageSettings = GetImageSettings(file.SourceFormat);
                        videoSettings.Framerate = imageSettings.MaxFramerate;
                        
                        AppLogger.Info($"[MainViewModel] Animated image optimize via FFMPEG: {file.MediaFile.FilePath} | format={ext} | quality={videoSettings.Quality}% | fps={videoSettings.Framerate}");
                        resultTask = _videoOptimizer.OptimizeAsync(file.MediaFile.FilePath, videoSettings, progress, cts.Token);
                    }
                    else
                    {
                        var imageSettings = GetImageSettings(file.SourceFormat);
                        resultTask = _imageOptimizer.OptimizeAsync(file.MediaFile.FilePath, imageSettings, progress, cts.Token);
                    }
                    var result = await resultTask;

                    if (result.Success)
                    {
                        // PDF optimize produces one file but user prefers opening original (same folder, predictable)
                        var outputPath = ext == "PDF" ? null : result.OutputPath;
                        file.SetOptimizationResult(result.OutputSizeBytes, outputPath);
                        // 0% экономии = не удалось оптимизировать → показываем reject, как при ошибке
                        file.Status = file.PercentageSaved is 0
                            ? FileProcessingStatus.Error
                            : FileProcessingStatus.Success;
                    }
                    else
                    {
                        file.ErrorMessage = result.ErrorMessage;
                        file.Status = FileProcessingStatus.Error;
                    }
                }
                catch (OperationCanceledException)
                {
                    file.ErrorMessage = "Cancelled";
                    file.Status = FileProcessingStatus.Error;
                }
                finally
                {
                    lock (_fileCancellation) { _fileCancellation.Remove(file); }
                }
            }
        }
        finally
        {
            _isOptimizing = false;
        }
    }

    /// <summary>
    /// Maps file extension (SourceFormat) to the user-selected quality percentage.
    /// Reads from the specific UI settings collections (Image/Video/Document).
    /// </summary>
    private int GetQualityForFormat(string sourceFormat)
    {
        var ext = sourceFormat.ToUpperInvariant().TrimStart('.');
        var formatName = ext switch
        {
            "JPG" or "JPEG" => "JPEG",
            "PNG" => "PNG",
            "WEBP" => "WebP",
            "AVIF" => "AVIF",
            "GIF" => "GIF",
            "APNG" => "APNG",
            "HEIC" or "HEIF" => "HEIC",
            "TIF" or "TIFF" => "TIFF",
            "BMP" => "BMP",
            "TGA" => "TGA",
            "ICO" => "ICO",
            "PDF" => "PDF",
            "MP4" or "WEBM" or "MKV" or "MOV" or "AVI" => "Video",
            _ => "JPEG"
        };

        if (formatName == "Video")
        {
            var videoQualityItem = VideoQualitySettingsItems.FirstOrDefault(i => i.Label == "Video quality");
            return videoQualityItem != null ? (int)Math.Round(videoQualityItem.SliderValue) : 80;
        }

        if (formatName == "PDF")
        {
            var pdfQualityItem = DocumentsPdfSettingsItems.FirstOrDefault(i => i.Label == "Embedded Image Quality");
            return pdfQualityItem != null ? (int)Math.Round(pdfQualityItem.SliderValue) : 80;
        }

        var imageQualityItem = ImageQualitySettingsItems.FirstOrDefault(i => 
            string.Equals(i.Label, formatName, StringComparison.OrdinalIgnoreCase));
        
        return imageQualityItem != null ? (int)Math.Round(imageQualityItem.SliderValue) : 80;
    }

    private ImageSettings GetImageSettings(string format)
    {
        var quality = GetQualityForFormat(format);
        var resizeItem = ImageResizeSettingsItems.FirstOrDefault();
        
        int? GetDim(string? val) => int.TryParse(val, out var d) ? d : null;

        var maxHeight = resizeItem != null ? GetDim(resizeItem.InputValue) : null;

        var removeMetadataItem = ImageMetadataSettingsItems.FirstOrDefault(i => i.Label == "Remove EXIF & Metadata");
        var removeMetadata = removeMetadataItem?.IsToggleChecked ?? false;

        var bgColorItem = ImageMetadataSettingsItems.FirstOrDefault(i => i.Label == "Transparency Background");
        var bgColorHex = bgColorItem?.InputValue ?? "#FFFFFF";

        var fpsItem = ImageAnimatedSettingsItems.FirstOrDefault(i => i.Label == "Max Framerate");
        int? fps = null;
        if (fpsItem?.SelectedComboBoxItem != null && fpsItem.SelectedComboBoxItem != "Original")
        {
            var cleanText = fpsItem.SelectedComboBoxItem.Replace(" FPS", "", StringComparison.OrdinalIgnoreCase)
                                                        .Replace(" fps", "", StringComparison.OrdinalIgnoreCase)
                                                        .Trim();
            if (int.TryParse(cleanText, out var parsed))
                fps = parsed;
        }

        return new ImageSettings
        {
            Quality = quality,
            MaxWidth = null, // Width is calculated proportionally
            MaxHeight = maxHeight,
            RemoveMetadata = removeMetadata,
            BackgroundColorHex = bgColorHex,
            MaxFramerate = fps
        };
    }

    private PdfSettings GetPdfSettings()
    {
        var qualityItem = DocumentsPdfSettingsItems.FirstOrDefault(i => i.Label == "Embedded Image Quality");
        var quality = qualityItem != null ? (int)Math.Round(qualityItem.SliderValue) : 80;

        var dpiItem = DocumentsPdfSettingsItems.FirstOrDefault(i => i.Label == "Max Image DPI");
        int? dpi = null;
        if (dpiItem?.SelectedComboBoxItem != null && dpiItem.SelectedComboBoxItem != "Original")
        {
            var cleanText = dpiItem.SelectedComboBoxItem.Replace(" DPI", "", StringComparison.OrdinalIgnoreCase).Trim();
            if (int.TryParse(cleanText, out var parsed))
                dpi = parsed;
        }

        var removeMetadataItem = DocumentsPdfSettingsItems.FirstOrDefault(i => i.Label == "Remove Bookmarks & Metadata");
        var removeMetadata = removeMetadataItem?.IsToggleChecked ?? false;

        return new PdfSettings
        {
            ImageQuality = quality,
            MaxDpi = dpi,
            RemoveMetadata = removeMetadata
        };
    }

    private VideoSettings GetVideoSettings()
    {
        var qualityItem = VideoQualitySettingsItems.FirstOrDefault(i => i.Label == "Video quality");
        var quality = qualityItem != null ? (int)Math.Round(qualityItem.SliderValue) : 80;

        var presetItem = VideoQualitySettingsItems.FirstOrDefault(i => i.Label == "Compression Effort");
        var preset = presetItem?.SelectedComboBoxItem ?? "Balanced";

        var removeMetadataItem = VideoQualitySettingsItems.FirstOrDefault(i => i.Label == "Remove Metadata");
        var removeMetadata = removeMetadataItem?.IsToggleChecked ?? false;

        var maxHeightItem = VideoResolutionSettingsItems.FirstOrDefault(i => i.Label == "Max Resolution");
        int? maxHeight = null;
        if (maxHeightItem?.SelectedComboBoxItem != null && maxHeightItem.SelectedComboBoxItem != "Original")
        {
            if (int.TryParse(maxHeightItem.SelectedComboBoxItem.Replace("p", ""), out var parsed))
                maxHeight = parsed;
        }

        var framerateItem = VideoResolutionSettingsItems.FirstOrDefault(i => i.Label == "Framerate");
        int? fps = null;
        if (framerateItem?.SelectedComboBoxItem != null && framerateItem.SelectedComboBoxItem != "Original")
        {
            var cleanText = framerateItem.SelectedComboBoxItem.Replace(" FPS", "", StringComparison.OrdinalIgnoreCase)
                                                              .Replace(" fps", "", StringComparison.OrdinalIgnoreCase)
                                                              .Trim();
            if (int.TryParse(cleanText, out var parsed))
                fps = parsed;
        }

        var removeAudioItem = VideoAudioSettingsItems.FirstOrDefault(i => i.Label == "Remove Audio Track");
        var removeAudio = removeAudioItem?.IsToggleChecked ?? false;

        var audioBitrateItem = VideoAudioSettingsItems.FirstOrDefault(i => i.Label == "Audio Bitrate");
        var audioBitrate = 192; // Default when "Original" or invalid
        if (audioBitrateItem?.SelectedComboBoxItem != null && audioBitrateItem.SelectedComboBoxItem != "Original")
        {
            var cleanText = audioBitrateItem.SelectedComboBoxItem.Replace(" kbps", "", StringComparison.OrdinalIgnoreCase).Trim();
            if (int.TryParse(cleanText, out var parsed))
                audioBitrate = parsed;
        }

        return new VideoSettings
        {
            Quality = quality,
            CompressionPreset = preset,
            RemoveMetadata = removeMetadata,
            MaxHeight = maxHeight,
            Framerate = fps,
            RemoveAudio = removeAudio,
            AudioBitrate = audioBitrate
        };
    }

    private string GetDefaultConversionFormat(string sourceFormat)
    {
        var ext = sourceFormat.ToUpperInvariant().TrimStart('.');
        string settingLabel;

        if (ext is "SVG")
            settingLabel = "Vector / SVG";
        else if (ext is "PSD" || ext is "CR2" or "NEF" or "ARW" or "DNG")
            settingLabel = "RAW / PSD";
        else if (ext is "PDF")
        {
            var pdfItem = DocumentsConversionDefaultsItems.FirstOrDefault(i => i.Label == "PDF to Image");
            return pdfItem?.SelectedComboBoxItem ?? "JPEG";
        }
        else if (VideoFormats.Contains(ext))
        {
            var videoItem = VideoConversionDefaultsItems.FirstOrDefault(i => i.Label == "Default Video Format");
            return videoItem?.SelectedComboBoxItem ?? "MP4";
        }
        else
            settingLabel = "Raster Images";

        var item = ImageConversionDefaultsItems.FirstOrDefault(i => i.Label == settingLabel);
        var result = item?.SelectedComboBoxItem ?? "WebP";
        
        AppLogger.Info($"[MainViewModel] Default format for {ext} (Label: {settingLabel}) resolved to: {result}");
        return result;
    }

    [RelayCommand]
    private void ClearFiles()
    {
        ActiveFiles.Clear();
    }

    private static async Task LoadThumbnailAsync(FileItemViewModel fileItem)
    {
        var ext = fileItem.SourceFormat.ToUpperInvariant();
        var isVideo = VideoFormats.Contains(ext);

        try
        {
            if (isVideo)
            {
                VideoOptimizerService.EnsureFfmpegReady();
                var tempDir = Path.Combine(Path.GetTempPath(), "ImgoThumbnails");
                Directory.CreateDirectory(tempDir);
                var tempPath = Path.Combine(tempDir, Guid.NewGuid().ToString("N") + ".jpg");

                await Task.Run(() =>
                    FFMpeg.Snapshot(fileItem.MediaFile.FilePath, tempPath, new System.Drawing.Size(32, 32), TimeSpan.FromSeconds(0.5)));

                var thumbnail = await Task.Run(() =>
                {
                    var bi = new BitmapImage();
                    bi.BeginInit();
                    bi.UriSource = new Uri(tempPath);
                    bi.CacheOption = BitmapCacheOption.OnLoad;
                    bi.DecodePixelWidth = 32;
                    bi.DecodePixelHeight = 32;
                    bi.EndInit();
                    bi.Freeze();
                    return bi;
                });

                fileItem.Thumbnail = thumbnail;
                try { File.Delete(tempPath); } catch { /* ignore */ }
            }
            else
            {
                var thumbnail = await Task.Run(() =>
                {
                    var bi = new BitmapImage();
                    bi.BeginInit();
                    bi.UriSource = new Uri(fileItem.MediaFile.FilePath);
                    bi.DecodePixelWidth = 32;
                    bi.DecodePixelHeight = 32;
                    bi.CacheOption = BitmapCacheOption.OnLoad;
                    bi.EndInit();
                    bi.Freeze();
                    return bi;
                });

                fileItem.Thumbnail = thumbnail;
            }
        }
        catch
        {
            // Thumbnail generation failed — leave null
        }
    }

    // ── Window commands ───────────────────────────────────────────
    [RelayCommand]
    private void MinimizeWindow()
    {
        WindowState = WindowState.Minimized;
    }

    [RelayCommand]
    private void MaximizeRestoreWindow()
    {
        WindowState = WindowState == WindowState.Maximized
            ? WindowState.Normal
            : WindowState.Maximized;
    }

    [RelayCommand]
    private void CloseWindow()
    {
        Application.Current.Shutdown();
    }
}
