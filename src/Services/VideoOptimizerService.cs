using System.Diagnostics;
using System.IO;
using System.Reflection;
using FFMpegCore;
using FFMpegCore.Enums;
using Imgo.Models;

namespace Imgo.Services;

/// <summary>
/// Optimizes video files using embedded FFmpeg. Saves next to original with "_optimized" suffix.
/// Extracts ffmpeg/ffprobe to AppData on first use. Uses CRF mapping: qualityPercent 10–100 → CRF = 55 - (0.4 * qualityPercent).
/// </summary>
public sealed class VideoOptimizerService : IVideoOptimizer
{
    private static readonly object ConfigureLock = new();
    private static bool _configured;

    public async Task<ProcessingResult> OptimizeAsync(
        string inputPath,
        VideoSettings settings,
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

        EnsureFfmpegConfigured();
        EnsureFfmpegExtracted();

        var dir = Path.GetDirectoryName(inputPath) ?? ".";
        var fileName = Path.GetFileNameWithoutExtension(inputPath);
        var ext = Path.GetExtension(inputPath);
        var outputPath = Path.Combine(dir, fileName + "_optimized" + ext);
        var originalSize = new FileInfo(inputPath).Length;
        LogInfo(inputPath, $"Start optimize | size={originalSize} | output={outputPath}");

        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            progress?.Report(0.05);

            // 10-100% -> CRF 51-18 (lower CRF is better quality)
            // 100% -> 18
            // 10% -> 51
            // Formula: CRF = 51 - ((quality-10)/90 * 33)
            var crfValue = 51 - ((settings.Quality - 10) / 90.0 * 33.0);
            var crf = (int)Math.Clamp(crfValue, 18, 51);
            LogInfo(inputPath, $"CRF={crf} (qualityPercent={settings.Quality})");

            // Mapping presets: Fast, Balanced, Thorough, Maximum
            var preset = settings.CompressionPreset switch
            {
                "Fast" => Speed.Fast,
                "Balanced" => Speed.Medium,
                "Thorough" => Speed.Slow,
                "Maximum" => Speed.VerySlow,
                _ => Speed.Medium
            };

            TimeSpan duration = TimeSpan.Zero;
            try
            {
                var analysis = await FFProbe.AnalyseAsync(inputPath, cancellationToken: cancellationToken);
                duration = analysis.Duration;
                LogInfo(inputPath, $"FFProbe OK | duration={duration.TotalSeconds:F1}s");
            }
            catch (Exception ex)
            {
                LogInfo(inputPath, $"FFProbe duration failed: {ex.Message}, using fallback 60s");
                duration = TimeSpan.FromSeconds(60);
            }

            var extLower = ext.TrimStart('.').ToLowerInvariant();
            var isVp9 = extLower is "webm";
            var isGif = extLower is "gif";
            var isApng = extLower is "apng" or "png"; 

            bool hasAlpha = false;
            if (isVp9)
            {
                hasAlpha = await DetectAlphaChannelAsync(inputPath, cancellationToken);
                LogInfo(inputPath, $"hasAlpha={hasAlpha}");
            }

            var codecName = isVp9 ? "libvpx-vp9" : 
                            isGif ? "gif" : 
                            isApng ? "apng" : "libx264";
                        
            LogInfo(inputPath, $"Codec: {codecName} | preset: {preset} | FPS: {(settings.Framerate?.ToString() ?? "Original")} | Height: {(settings.MaxHeight?.ToString() ?? "Original")} | metadata: {!settings.RemoveMetadata} | starting FFmpeg...");

            await FFMpegArguments
                .FromFileInput(inputPath, verifyExists: false, inputOptions =>
                {
                    if (isVp9 && hasAlpha)
                    {
                        inputOptions.WithCustomArgument("-c:v libvpx-vp9");
                    }
                })
                .OutputToFile(outputPath, overwrite: true, options =>
                {
                    if (isGif)
                    {
                        options.WithVideoCodec("gif");
                    }
                    else if (isApng)
                    {
                        options.WithVideoCodec("apng").WithCustomArgument("-plays 0");
                    }
                    else if (isVp9)
                    {
                        var vp9Speed = preset switch
                        {
                            Speed.VerySlow => 0,
                            Speed.Slow => 1,
                            Speed.Medium => 2,
                            Speed.Fast => 3,
                            Speed.Faster or Speed.VeryFast => 4,
                            _ => 2
                        };

                        options.WithVideoCodec("libvpx-vp9")
                            .WithAudioCodec("libopus")
                            .WithCustomArgument($"-crf {crf} -b:v 0 -speed {vp9Speed}");

                        if (hasAlpha)
                        {
                            options.WithCustomArgument("-pix_fmt yuva420p -auto-alt-ref 0");
                        }
                    }
                    else
                    {
                        options.WithVideoCodec(VideoCodec.LibX264)
                            .WithConstantRateFactor(crf)
                            .WithSpeedPreset(preset)
                            .WithFastStart();

                        if (settings.RemoveAudio)
                        {
                            options.DisableChannel(Channel.Audio);
                        }
                        else
                        {
                            options.WithAudioCodec(AudioCodec.Aac)
                                   .WithAudioBitrate(settings.AudioBitrate);
                        }
                    }

                    if (settings.Framerate.HasValue)
                    {
                        options.WithFramerate(settings.Framerate.Value);
                    }

                    if (settings.MaxHeight.HasValue)
                    {
                        options.WithVideoFilters(filter => filter.Scale(-1, settings.MaxHeight.Value));
                    }

                    if (settings.RemoveMetadata)
                    {
                        options.WithCustomArgument("-map_metadata -1");
                    }
                })
                .NotifyOnProgress((p) => progress?.Report(0.05 + 0.9 * (p / 100.0)), duration)
                .CancellableThrough(cancellationToken)
                .ProcessAsynchronously();

            LogInfo(inputPath, "FFmpeg completed");
            cancellationToken.ThrowIfCancellationRequested();
            progress?.Report(1.0);

            var outputSize = new FileInfo(outputPath).Length;

            if (outputSize >= originalSize)
            {
                LogInfo(inputPath, $"Output {outputSize} >= original {originalSize}, discarding");
                try { File.Delete(outputPath); } catch { /* ignore */ }
                return new ProcessingResult
                {
                    Success = true,
                    OutputPath = string.Empty,
                    OutputSizeBytes = originalSize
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
            if (File.Exists(outputPath)) try { File.Delete(outputPath); } catch { /* ignore */ }
            throw;
        }
        catch (Exception ex)
        {
            LogError(inputPath, ex);
            if (File.Exists(outputPath)) try { File.Delete(outputPath); } catch { /* ignore */ }
            return new ProcessingResult
            {
                Success = false,
                OutputPath = string.Empty,
                OutputSizeBytes = 0,
                ErrorMessage = ex.Message
            };
        }
    }

    /// <summary>
    /// Ensures FFmpeg binaries are configured and extracted. Call before any FFmpeg/FFProbe operation (e.g. thumbnails).
    /// </summary>
    public static void EnsureFfmpegReady()
    {
        EnsureFfmpegConfigured();
        EnsureFfmpegExtracted();
    }

    private static void EnsureFfmpegConfigured()
    {
        if (_configured) return;
        lock (ConfigureLock)
        {
            if (_configured) return;
            var ffmpegDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Imgo", "FFmpeg");
            GlobalFFOptions.Configure(options => options.BinaryFolder = ffmpegDir);
            AppLogger.Info($"[VideoOptimizer] FFmpeg binary folder: {ffmpegDir}");
            _configured = true;
        }
    }

    private static void EnsureFfmpegExtracted()
    {
        var ffmpegDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Imgo", "FFmpeg");
        var ffmpegPath = Path.Combine(ffmpegDir, "ffmpeg.exe");
        var ffprobePath = Path.Combine(ffmpegDir, "ffprobe.exe");

        if (File.Exists(ffmpegPath) && File.Exists(ffprobePath))
        {
            Trace.WriteLine($"[VideoOptimizer] FFmpeg binaries found: {ffmpegDir}");
            return;
        }

        AppLogger.Info($"[VideoOptimizer] Extracting FFmpeg binaries to: {ffmpegDir}");
        Directory.CreateDirectory(ffmpegDir);
        var asm = Assembly.GetExecutingAssembly();
        var ns = asm.GetName().Name ?? "Imgo";

        ExtractResource(asm, $"{ns}.Resources.FFmpeg.ffmpeg.exe", ffmpegPath);
        LogInfo("(init)", "Extracted ffmpeg.exe");
        ExtractResource(asm, $"{ns}.Resources.FFmpeg.ffprobe.exe", ffprobePath);
        LogInfo("(init)", "Extracted ffprobe.exe");
    }

    private static void ExtractResource(Assembly asm, string resourceName, string destPath)
    {
        if (File.Exists(destPath)) return;

        using var stream = asm.GetManifestResourceStream(resourceName);
        if (stream == null)
            throw new InvalidOperationException($"Embedded resource not found: {resourceName}");

        using var fs = File.Create(destPath);
        stream.CopyTo(fs);
    }

    /// <summary>
    /// Detects alpha channel in a video file by checking stream tags (alpha_mode)
    /// and pixel format via ffprobe with the libvpx-vp9 decoder forced.
    /// </summary>
    internal static async Task<bool> DetectAlphaChannelAsync(string inputPath, CancellationToken ct = default)
    {
        try
        {
            var ffprobeDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Imgo", "FFmpeg");
            var ffprobePath = Path.Combine(ffprobeDir, "ffprobe.exe");
            if (!File.Exists(ffprobePath))
                return false;

            var psi = new ProcessStartInfo
            {
                FileName = ffprobePath,
                Arguments = $"-v error -select_streams v:0 -show_entries stream_tags=alpha_mode:stream=pix_fmt -of csv=p=0 \"{inputPath}\"",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            using var proc = Process.Start(psi);
            if (proc == null) return false;

            var output = await proc.StandardOutput.ReadToEndAsync(ct);
            await proc.WaitForExitAsync(ct);

            LogInfo(inputPath, $"Alpha probe output: {output.Trim()}");

            if (output.Contains("alpha_mode=1", StringComparison.OrdinalIgnoreCase) ||
                output.Contains(",1", StringComparison.Ordinal))
                return true;

            if (output.Contains("yuva", StringComparison.OrdinalIgnoreCase))
                return true;

            return false;
        }
        catch (Exception ex)
        {
            LogInfo(inputPath, $"Alpha detection failed: {ex.Message}");
            return false;
        }
    }

    private static void LogError(string inputPath, Exception ex)
    {
        AppLogger.Error($"[VideoOptimizer] Error processing '{inputPath}'", ex);
    }

    private static void LogInfo(string inputPath, string message)
    {
        AppLogger.Info($"[VideoOptimizer] {inputPath} | {message}");
    }
}
