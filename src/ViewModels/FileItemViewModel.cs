using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Imgo.Models;

namespace Imgo.ViewModels;

public enum FileProcessingStatus
{
    Pending,
    Loading,
    Success,
    Error
}

public partial class FileItemViewModel : ObservableObject
{
    public MediaFile MediaFile { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSpinnerVisible))]
    [NotifyPropertyChangedFor(nameof(IsCheckVisible))]
    [NotifyPropertyChangedFor(nameof(IsRejectVisible))]
    private FileProcessingStatus _status = FileProcessingStatus.Loading;

    [ObservableProperty]
    private string _fileName = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasOptimizationResult))]
    private string _newSizeFormatted = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasOptimizationResult))]
    [NotifyPropertyChangedFor(nameof(PercentageFormatted))]
    private int? _percentageSaved;

    [ObservableProperty]
    private ImageSource? _thumbnail;

    /// <summary>
    /// Progress of the current operation (0.0–1.0). Raw value from the optimizer.
    /// </summary>
    [ObservableProperty]
    private double _progress;

    /// <summary>
    /// Smoothed progress (0.0–1.0) for display. Animates toward Progress for fluid UI.
    /// </summary>
    [ObservableProperty]
    private double _displayedProgress;

    private DispatcherTimer? _progressTimer;

    /// <summary>
    /// Error message when Status is Error (for logging/debugging; not shown to user).
    /// </summary>
    [ObservableProperty]
    private string? _errorMessage;

    /// <summary>
    /// Path to the output file after successful optimization/conversion.
    /// Null for PDF (multiple outputs possible) or before processing.
    /// </summary>
    [ObservableProperty]
    private string? _outputFilePath;

    /// <summary>
    /// Original file size formatted (e.g. "1.2 MB").
    /// </summary>
    public string OriginalSizeFormatted => FormatFileSize(MediaFile.FileSize);

    /// <summary>
    /// True when optimization has completed and we have new size + percentage.
    /// </summary>
    public bool HasOptimizationResult => !string.IsNullOrEmpty(NewSizeFormatted) && PercentageSaved.HasValue;

    /// <summary>
    /// Formatted percentage for display (e.g. "85%").
    /// </summary>
    public string PercentageFormatted => PercentageSaved.HasValue ? $"{PercentageSaved}%" : string.Empty;

    /// <summary>
    /// Source format extracted from the file extension (e.g. "PNG", "JPEG").
    /// </summary>
        public string SourceFormat { get; }

        /// <summary>
        /// Available target formats for this specific file, based on its extension.
        /// </summary>
        public IReadOnlyList<string> AvailableTargetFormats { get; }

        /// <summary>
        /// Target format for Convert mode (e.g. "WebP", "JPEG").
        /// </summary>
        [ObservableProperty]
        private string _targetFormat = string.Empty;

        public bool IsSpinnerVisible => Status == FileProcessingStatus.Loading;
        public bool IsCheckVisible => Status == FileProcessingStatus.Success;
        public bool IsRejectVisible => Status == FileProcessingStatus.Error;

        [RelayCommand]
        private void OpenInExplorer()
        {
            // PDF can produce multiple outputs → always open original
            bool useOutput = SourceFormat != "PDF"
                && !string.IsNullOrEmpty(OutputFilePath)
                && File.Exists(OutputFilePath);
            var path = useOutput ? OutputFilePath! : MediaFile.FilePath;
            if (!File.Exists(path))
                return;
            try
            {
                Process.Start("explorer.exe", $"/select,\"{path}\"");
            }
            catch { /* ignore */ }
        }

        public FileItemViewModel(MediaFile mediaFile)
        {
            MediaFile = mediaFile;
            FileName = mediaFile.FileName;
            SourceFormat = Path.GetExtension(mediaFile.FilePath)
                .TrimStart('.')
                .ToUpperInvariant();
                
            AvailableTargetFormats = FormatMapper.GetAvailableTargetFormats(SourceFormat);
            // We don't set TargetFormat here, we let MainViewModel handle it during AddFiles
        }

    partial void OnProgressChanged(double value)
    {
        StartProgressSmoothing();
    }

    partial void OnStatusChanged(FileProcessingStatus value)
    {
        if (value != FileProcessingStatus.Loading)
            _progressTimer?.Stop();
    }

    private void StartProgressSmoothing()
    {
        _progressTimer?.Stop();
        var dispatcher = Application.Current.Dispatcher;
        _progressTimer = new DispatcherTimer(DispatcherPriority.Render)
        {
            Interval = TimeSpan.FromMilliseconds(16) // ~60fps
        };
        _progressTimer.Tick += (_, _) =>
        {
            const double lerp = 0.25;
            var diff = Progress - DisplayedProgress;
            if (Math.Abs(diff) < 0.005)
            {
                DisplayedProgress = Progress;
                _progressTimer.Stop();
                return;
            }
            DisplayedProgress += diff * lerp;
        };
        _progressTimer.Start();
    }

    /// <summary>
    /// Sets the optimization/conversion result. Call when processing completes.
    /// </summary>
    /// <param name="newSizeBytes">Output file size.</param>
    /// <param name="outputPath">Output file path. Pass null for PDF (multiple outputs).</param>
    public void SetOptimizationResult(long newSizeBytes, string? outputPath = null)
    {
        NewSizeFormatted = FormatFileSize(newSizeBytes);
        var original = MediaFile.FileSize;
        PercentageSaved = original > 0
            ? (int)Math.Round((1 - (double)newSizeBytes / original) * 100)
            : 0;
        OutputFilePath = outputPath;
    }

    private static string FormatFileSize(long bytes)
    {
        string[] suffixes = ["B", "KB", "MB", "GB"];
        int i = 0;
        double value = bytes;
        while (value >= 1024 && i < suffixes.Length - 1)
        {
            value /= 1024;
            i++;
        }

        return i == 0
            ? $"{value} {suffixes[i]}"
            : $"{value:0.#} {suffixes[i]}";
    }
}
