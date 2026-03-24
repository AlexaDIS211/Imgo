using System.Diagnostics;
using System.IO;
using ImageMagick;
using Imgo.Models;

namespace Imgo.Services;

/// <summary>
/// Optimizes raster images using Magick.NET. Saves next to original with "_optimized" suffix.
/// Errors are logged via <see cref="Trace"/> for debugging; user sees only reject icon.
/// </summary>
public sealed class ImageOptimizerService : IImageOptimizer
{
    public async Task<ProcessingResult> OptimizeAsync(
        string inputPath,
        ImageSettings settings,
        IProgress<double>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (!File.Exists(inputPath))
        {
            LogError(inputPath, new FileNotFoundException("File not found.", inputPath));
            return new ProcessingResult
            {
                Success = false,
                OutputPath = string.Empty,
                OutputSizeBytes = 0,
                ErrorMessage = "File not found."
            };
        }

        var dir = Path.GetDirectoryName(inputPath) ?? ".";
        var fileName = Path.GetFileNameWithoutExtension(inputPath);
        var ext = Path.GetExtension(inputPath);

        // Formats that cannot be meaningfully optimized — skip
        if (ext.Equals(".svg", StringComparison.OrdinalIgnoreCase) ||
            ext.Equals(".cur", StringComparison.OrdinalIgnoreCase))
        {
            LogInfo(inputPath, $"{ext.TrimStart('.')} optimization is not supported, skipping");
            return new ProcessingResult
            {
                Success = false,
                OutputPath = string.Empty,
                OutputSizeBytes = 0,
                ErrorMessage = $"{ext.TrimStart('.').ToUpperInvariant()} optimization is not supported."
            };
        }

        var outputPath = Path.Combine(dir, fileName + "_optimized" + ext);
        var originalSize = new FileInfo(inputPath).Length;
        LogInfo(inputPath, "Start optimize");

        try
        {
            await Task.Run(() =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                progress?.Report(0.1);

                var extLower = ext.TrimStart('.').ToLowerInvariant();

                if (extLower is "gif" or "apng")
                {
                    OptimizeAnimation(inputPath, outputPath, extLower, settings.Quality, progress, cancellationToken);
                }
                else if (extLower is "ico")
                {
                    OptimizeIco(inputPath, outputPath, MagickFormat.Ico, settings.Quality, progress, cancellationToken);
                }
                else
                {
                    OptimizeSingleFrame(inputPath, outputPath, extLower, settings, progress, cancellationToken);
                }

                progress?.Report(1.0);
            }, cancellationToken);

            cancellationToken.ThrowIfCancellationRequested();

            var outputSize = new FileInfo(outputPath).Length;

            // Никогда не отдавать файл больше оригинала — при оптимизации размер только уменьшается
            if (outputSize >= originalSize)
            {
                LogInfo(inputPath, $"Output {outputSize} >= original {originalSize}, discarding");
                try { File.Delete(outputPath); } catch { /* ignore */ }
                return new ProcessingResult
                {
                    Success = true,
                    OutputPath = string.Empty,
                    OutputSizeBytes = originalSize // 0% сэкономлено — оставили оригинал
                };
            }

            LogInfo(inputPath, $"OK: {originalSize} → {outputSize} ({100 - outputSize * 100 / originalSize}% saved)");
            return new ProcessingResult
            {
                Success = true,
                OutputPath = outputPath,
                OutputSizeBytes = outputSize
            };
        }
        catch (OperationCanceledException)
        {
            if (File.Exists(outputPath))
            {
                try { File.Delete(outputPath); } catch { /* ignore */ }
            }
            throw;
        }
        catch (MagickException ex)
        {
            LogError(inputPath, ex);
            if (File.Exists(outputPath))
            {
                try { File.Delete(outputPath); } catch { /* ignore */ }
            }
            return new ProcessingResult
            {
                Success = false,
                OutputPath = string.Empty,
                OutputSizeBytes = 0,
                ErrorMessage = ex.Message
            };
        }
        catch (Exception ex)
        {
            LogError(inputPath, ex);
            if (File.Exists(outputPath))
            {
                try { File.Delete(outputPath); } catch { /* ignore */ }
            }
            return new ProcessingResult
            {
                Success = false,
                OutputPath = string.Empty,
                OutputSizeBytes = 0,
                ErrorMessage = ex.Message
            };
        }
    }

    private static void OptimizeSingleFrame(
        string inputPath,
        string outputPath,
        string extLower,
        ImageSettings settings,
        IProgress<double>? progress,
        CancellationToken cancellationToken)
    {
        using var image = new MagickImage(inputPath);
        cancellationToken.ThrowIfCancellationRequested();
        progress?.Report(0.5);
        if (settings.RemoveMetadata)
        {
            image.Strip();
        }

        if (image.HasAlpha && !string.IsNullOrWhiteSpace(settings.BackgroundColorHex))
        {
            try
            {
                image.BackgroundColor = new MagickColor(settings.BackgroundColorHex);
            }
            catch (Exception ex)
            {
                AppLogger.Error($"[ImageOptimizer] Invalid background color {settings.BackgroundColorHex}", ex);
            }
        }

        if (settings.MaxWidth.HasValue || settings.MaxHeight.HasValue)
        {
            var geometry = new MagickGeometry(
                (uint)(settings.MaxWidth ?? 0), 
                (uint)(settings.MaxHeight ?? 0)) 
            { 
                IgnoreAspectRatio = false,
                Greater = true
            };
            image.Resize(geometry);
        }

        switch (extLower)
        {
            case "jpg":
            case "jpeg":
                image.Quality = (uint)settings.Quality;
                break;
            case "webp":
                image.Quality = (uint)settings.Quality;
                if (settings.Quality >= 95)
                    image.Settings.SetDefine(MagickFormat.WebP, "lossless", "true");
                break;
            case "avif":
                image.Quality = (uint)settings.Quality;
                if (settings.Quality >= 95)
                    image.Settings.SetDefine(MagickFormat.Avif, "lossless", "true");
                break;
            case "png":
                // PNG: Quantize без дизеринга — сплошные блоки цвета сжимаются лучше. Magick Quantize хуже pngquant.
                var pngColors = 64 + (int)Math.Round((settings.Quality - 10) * 192.0 / 85);
                pngColors = Math.Clamp(pngColors, 64, 256);
                var pngQuantize = new QuantizeSettings
                {
                    Colors = (uint)pngColors,
                    DitherMethod = DitherMethod.No // без дизеринга — меньше размер, меньше шум
                };
                image.Quantize(pngQuantize);
                image.Settings.SetDefine(MagickFormat.Png, "compression-level", "9");
                image.Settings.SetDefine(MagickFormat.Png, "compression-filter", "5");
                break;
            case "bmp":
                // BMP: 8-bit indexed palette mode — quality controls color count (64–256)
                var bmpColors = 64 + (int)Math.Round((settings.Quality - 10) * 192.0 / 85);
                bmpColors = Math.Clamp(bmpColors, 64, 256);
                LogInfo(inputPath, $"BMP: quality={settings.Quality}, colors={bmpColors}");
                image.Quantize(new QuantizeSettings { Colors = (uint)bmpColors, DitherMethod = DitherMethod.No });
                image.ColorType = ColorType.Palette;
                image.Depth = 8;
                image.Write(outputPath, MagickFormat.Bmp3);
                return;
            case "tga":
                // TGA: quantize colors + RLE compression
                var tgaColors = 64 + (int)Math.Round((settings.Quality - 10) * 192.0 / 85);
                tgaColors = Math.Clamp(tgaColors, 64, 256);
                var tgaQuantize = new QuantizeSettings
                {
                    Colors = (uint)tgaColors,
                    DitherMethod = DitherMethod.No
                };
                image.Quantize(tgaQuantize);
                image.Settings.SetDefine(MagickFormat.Tga, "compression", "rle");
                break;
            case "tif":
            case "tiff":
                // TIFF: LZW compression + quantize
                var tiffColors = 64 + (int)Math.Round((settings.Quality - 10) * 192.0 / 85);
                tiffColors = Math.Clamp(tiffColors, 64, 256);
                var tiffQuantize = new QuantizeSettings
                {
                    Colors = (uint)tiffColors,
                    DitherMethod = DitherMethod.No
                };
                image.Quantize(tiffQuantize);
                image.Settings.Compression = CompressionMethod.LZW;
                break;
            case "heic":
            case "heif":
                image.Quality = (uint)settings.Quality;
                break;
            default:
                image.Quality = (uint)settings.Quality;
                break;
        }

        image.Write(outputPath);
    }

    private static void OptimizeAnimation(
        string inputPath,
        string outputPath,
        string extLower,
        int qualityPercent,
        IProgress<double>? progress,
        CancellationToken cancellationToken)
    {
        LogInfo(inputPath, "GIF/APNG: loading collection");

        // Map qualityPercent (10–95) → colors (64–256): lower quality = fewer colors = smaller file
        var colors = 64 + (int)Math.Round((qualityPercent - 10) * 192.0 / 85);
        colors = Math.Clamp(colors, 64, 256);

        // Map qualityPercent (10–95) → fuzz (5%–0%): lower quality = more fuzz = bigger identical regions between frames
        var fuzzPercent = (95 - qualityPercent) * 5.0 / 85;
        fuzzPercent = Math.Clamp(fuzzPercent, 0, 5);

        var quantizeSettings = new QuantizeSettings
        {
            Colors = (uint)colors,
            DitherMethod = DitherMethod.No // without dithering — smaller file size
        };

        LogInfo(inputPath, $"GIF/APNG: colors={colors}, fuzz={fuzzPercent:F1}%");

        using var collection = new MagickImageCollection(inputPath);
        LogInfo(inputPath, $"GIF/APNG: collection loaded, {collection.Count} frames");
        cancellationToken.ThrowIfCancellationRequested();
        progress?.Report(0.3);

        try
        {
            collection.Quantize(quantizeSettings);
            cancellationToken.ThrowIfCancellationRequested();
            progress?.Report(0.5);

            // Set fuzz on each frame so Optimize() treats similar pixels as identical
            foreach (var frame in collection)
            {
                frame.ColorFuzz = new Percentage(fuzzPercent);
            }

            progress?.Report(0.7);
            
            // APNG throws VideoDelegateFailed if Optimize() is called. Just quantify and write.
            if (extLower != "apng")
            {
                collection.Optimize();
            }
        }
        catch (MagickOptionErrorException ex) when (ex.Message.Contains("images are not the same size", StringComparison.OrdinalIgnoreCase))
        {
            // Optimize падает при разном размере кадров. Coalesce() очень медленный (минуты для больших GIF).
            // Quantize уже применён — записываем без Optimize. GIF поддерживает кадры разного размера.
            LogInfo(inputPath, "GIF: frames different size, writing without Optimize");
            progress?.Report(0.8);
            if (extLower == "apng") collection.Write(outputPath, MagickFormat.Png);
            else collection.Write(outputPath);
            return;
        }

        cancellationToken.ThrowIfCancellationRequested();
        progress?.Report(0.9);
        if (extLower == "apng") collection.Write(outputPath, MagickFormat.Png);
        else collection.Write(outputPath);
    }

    private static void LogError(string inputPath, Exception ex)
    {
        AppLogger.Error($"[ImageOptimizer] Error processing '{inputPath}'", ex);
    }

    private static void OptimizeIco(
        string inputPath,
        string outputPath,
        MagickFormat outFormat,
        int qualityPercent,
        IProgress<double>? progress,
        CancellationToken cancellationToken)
    {
        LogInfo(inputPath, "ICO/CUR: loading collection");

        var colors = 64 + (int)Math.Round((qualityPercent - 10) * 192.0 / 85);
        colors = Math.Clamp(colors, 64, 256);

        LogInfo(inputPath, $"ICO/CUR: quality={qualityPercent}, colors={colors}");

        using var collection = new MagickImageCollection(inputPath);
        cancellationToken.ThrowIfCancellationRequested();
        progress?.Report(0.3);

        LogInfo(inputPath, $"ICO/CUR: {collection.Count} frames");

        var quantize = new QuantizeSettings
        {
            Colors = (uint)colors,
            DitherMethod = DitherMethod.No
        };

        foreach (var frame in collection)
        {
            cancellationToken.ThrowIfCancellationRequested();
            frame.Quantize(quantize);
        }

        progress?.Report(0.7);
        collection.Write(outputPath, outFormat);
        progress?.Report(1.0);
    }

    private static void LogInfo(string inputPath, string message)
    {
        AppLogger.Info($"[ImageOptimizer] {inputPath} | {message}");
    }
}
