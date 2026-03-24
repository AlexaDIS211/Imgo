using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Imgo.Models;

namespace Imgo.Services;

public interface IVideoConverter
{
    Task<ProcessingResult> ConvertAsync(
        string inputPath,
        string outputFormat,
        ConversionSettings settings,
        IProgress<double>? progress = null,
        CancellationToken cancellationToken = default);

    bool CanRead(string filePath);
    IReadOnlyList<string> SupportedInputFormats { get; }
    IReadOnlyList<string> SupportedOutputFormats { get; }
}
