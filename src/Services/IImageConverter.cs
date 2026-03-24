using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Imgo.Models;

namespace Imgo.Services;

public class ConversionSettings
{
    public string TargetFormat { get; set; } = "JPEG";
    public int Quality { get; set; } = 80;
}

public interface IImageConverter
{
    Task<ProcessingResult> ConvertAsync(
        string inputPath,
        string outputFormat,
        ImageSettings settings,
        IProgress<double>? progress = null,
        CancellationToken cancellationToken = default);

    bool CanRead(string filePath);
    IReadOnlyList<string> SupportedInputFormats { get; }
    IReadOnlyList<string> SupportedOutputFormats { get; }
}
