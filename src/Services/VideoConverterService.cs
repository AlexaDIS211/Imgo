using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using FFMpegCore;
using FFMpegCore.Enums;
using Imgo.Models;

namespace Imgo.Services;

public class VideoConverterService : IVideoConverter
{
    public IReadOnlyList<string> SupportedInputFormats { get; } = new List<string>
    {
        "MP4", "WEBM", "MKV", "MOV", "AVI"
    };

    // Note: To target animated images like GIF, WebP, APNG from video, that logic also goes here
    public IReadOnlyList<string> SupportedOutputFormats { get; } = new List<string>
    {
        "MP4", "WEBM", "MKV", "MOV", "AVI", "GIF", "WEBP", "APNG"
    };

    public bool CanRead(string filePath)
    {
        var ext = Path.GetExtension(filePath).TrimStart('.');
        return SupportedInputFormats.Contains(ext, StringComparer.OrdinalIgnoreCase);
    }

    public async Task<ProcessingResult> ConvertAsync(
        string inputPath,
        string outputFormat,
        ConversionSettings settings,
        IProgress<double>? progress = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            VideoOptimizerService.EnsureFfmpegReady();

            var fileInfo = new FileInfo(inputPath);
            var originalExt = fileInfo.Extension;
            var newFileName = fileInfo.Name.Replace(originalExt, $"_converted.{outputFormat.ToLowerInvariant()}");
            var outputPath = Path.Combine(fileInfo.DirectoryName ?? string.Empty, newFileName);

            var mediaInfo = await FFProbe.AnalyseAsync(inputPath, null, cancellationToken);
            var duration = mediaInfo.Duration;

            bool sourceHasAlpha = await VideoOptimizerService.DetectAlphaChannelAsync(inputPath, cancellationToken);

            var crf = MapQualityToCrf(settings.Quality);

            var inputExt = Path.GetExtension(inputPath).TrimStart('.').ToLowerInvariant();
            var isInputWebm = inputExt == "webm";

            var arguments = FFMpegArguments
                .FromFileInput(inputPath, verifyExists: true, inputOptions =>
                {
                    if (isInputWebm && sourceHasAlpha)
                    {
                        inputOptions.WithCustomArgument("-c:v libvpx-vp9");
                    }
                })
                .OutputToFile(outputPath, overwrite: true, options =>
                {
                    ApplyFormatOptions(options, outputFormat, crf, sourceHasAlpha);
                });

            // FFMpegCore Progress setup
            arguments.NotifyOnProgress(percent =>
            {
                // percent here is double 0-100 from FFMpegCore
                progress?.Report(percent / 100.0);
            }, duration);

            bool success = await arguments.CancellableThrough(cancellationToken).ProcessAsynchronously();

            if (success && File.Exists(outputPath))
            {
                var newSize = new FileInfo(outputPath).Length;
                progress?.Report(1.0);
                return new ProcessingResult
                {
                    Success = true,
                    OutputPath = outputPath,
                    OutputSizeBytes = newSize
                };
            }

            return new ProcessingResult
            {
                Success = false,
                OutputPath = string.Empty,
                OutputSizeBytes = 0,
                ErrorMessage = "FFmpeg conversion failed or output file not found."
            };
        }
        catch (OperationCanceledException)
        {
            throw; // Rethrow to let the caller handle cancellation
        }
        catch (Exception ex)
        {
            AppLogger.Error($"[VideoConverter] Failed to convert {inputPath} to {outputFormat}", ex);
            return new ProcessingResult
            {
                Success = false,
                OutputPath = string.Empty,
                OutputSizeBytes = 0,
                ErrorMessage = ex.Message
            };
        }
    }

    private static void ApplyFormatOptions(FFMpegArgumentOptions options, string outputFormat, int crf, bool sourceHasAlpha = false)
    {
        switch (outputFormat.ToUpperInvariant())
        {
            case "MP4":
            case "MKV":
            case "MOV":
                options.WithVideoCodec(VideoCodec.LibX264);
                options.WithConstantRateFactor(crf);
                options.WithAudioCodec(AudioCodec.Aac);
                options.WithCustomArgument($"-preset medium -crf {crf}");
                break;

            case "WEBM":
                options.WithVideoCodec("libvpx-vp9");
                options.WithAudioCodec("libopus");
                options.WithCustomArgument($"-crf {crf} -b:v 0 -speed 2");
                if (sourceHasAlpha)
                {
                    options.WithCustomArgument("-pix_fmt yuva420p -auto-alt-ref 0");
                }
                break;

            case "AVI":
                // Basic AVI 
                options.WithCustomArgument("-c:v mpeg4");
                options.WithAudioCodec(AudioCodec.LibMp3Lame);
                options.WithCustomArgument($"-q:v {Math.Max(2, crf / 2)}");
                break;

            case "GIF":
                // Limit framerate to keep size sane, and apply palettegen/paletteuse filters in a complex pipeline
                // But simplified here via basic ffmpeg direct conversion or custom arg
                options.WithCustomArgument("-vf \"fps=15,scale=320:-1:flags=lanczos,split[s0][s1];[s0]palettegen[p];[s1][p]paletteuse\"");
                // Ensure no audio
                options.DisableChannel(Channel.Audio);
                break;

            case "WEBP":
                // Animated WebP from Video
                options.WithCustomArgument("-c:v libwebp");
                options.WithCustomArgument($"-lossless 0 -compression_level 4 -q:v {Math.Max(1, 100 - crf)} -loop 0 -preset default -an -vsync 0");
                options.DisableChannel(Channel.Audio);
                break;
                
            case "APNG":
                options.WithCustomArgument("-plays 0");
                options.DisableChannel(Channel.Audio);
                break;

            default:
                options.WithVideoCodec(VideoCodec.LibX264);
                break;
        }
    }

    // Similar to VideoOptimizerService logic: qualityPercent (10-100) -> CRF (51-18)
    private static int MapQualityToCrf(int qualityPercent)
    {
        var percent = Math.Clamp(qualityPercent, 10, 100);
        // Map 100 -> CRF 18
        // Map 10 -> CRF 51
        double crf = 51.0 - ((percent - 10) / 90.0) * (51.0 - 18.0);
        return (int)Math.Round(crf);
    }
}
