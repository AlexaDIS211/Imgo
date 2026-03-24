using Imgo.Models;

namespace Imgo.Services;

/// <summary>
/// Service for optimizing video files (compression with CRF quality control).
/// </summary>
public interface IVideoOptimizer
{
    /// <summary>
    /// Optimizes a video file. Saves output next to original with "_optimized" suffix.
    /// </summary>
    /// <param name="inputPath">Path to the input video.</param>
    /// <param name="qualityPercent">Quality 10–100% (from FormatQualitySettings). 10 = max compression, 100 = min compression.</param>
    /// <param name="progress">Optional progress reporter (0.0–1.0).</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Processing result with output path, size, success flag, or error message.</returns>
    Task<ProcessingResult> OptimizeAsync(
        string inputPath,
        VideoSettings settings,
        IProgress<double>? progress = null,
        CancellationToken cancellationToken = default);
}
