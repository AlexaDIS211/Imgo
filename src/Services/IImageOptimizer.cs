using Imgo.Models;

namespace Imgo.Services;

/// <summary>
/// Service for optimizing raster images (compression with or without quality loss).
/// </summary>
public interface IImageOptimizer
{
    /// <summary>
    /// Optimizes an image file. Saves output next to original with "_optimized" suffix.
    /// </summary>
    /// <param name="inputPath">Path to the input image.</param>
    /// <param name="settings">Image settings (quality, resize, metadata, etc).</param>
    /// <param name="progress">Optional progress reporter (0.0–1.0).</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Processing result with output path, size, success flag, or error message.</returns>
    Task<ProcessingResult> OptimizeAsync(
        string inputPath,
        ImageSettings settings,
        IProgress<double>? progress = null,
        CancellationToken cancellationToken = default);
}
