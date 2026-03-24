using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using BrokenEvent.LibIcns;
using ImageMagick;
using Imgo.Models;

namespace Imgo.Services;

public class ImageConverterService : IImageConverter
{
    private static readonly HashSet<string> AnimatedFormats = new(StringComparer.OrdinalIgnoreCase)
    {
        "GIF", "APNG", "WEBP"
    };

    private static readonly HashSet<string> LossyFormats = new(StringComparer.OrdinalIgnoreCase)
    {
        "JPEG", "JPG", "WEBP", "AVIF", "HEIC", "HEIF"
    };

    public IReadOnlyList<string> SupportedInputFormats { get; } = new List<string>
    {
        "JPEG", "JPG", "PNG", "WEBP", "AVIF", "HEIC", "HEIF", "TIFF", "TIF", "BMP", "TGA", "ICO", "CUR", "ICNS", "GIF", "APNG", "PSD", "CR2", "NEF", "ARW", "DNG"
    };

    public IReadOnlyList<string> SupportedOutputFormats { get; } = new List<string>
    {
        "JPEG", "PNG", "WEBP", "AVIF", "TIFF", "BMP", "TGA", "ICO", "GIF", "APNG"
    };

    public bool CanRead(string filePath)
    {
        var ext = Path.GetExtension(filePath).TrimStart('.');
        return SupportedInputFormats.Contains(ext, StringComparer.OrdinalIgnoreCase);
    }

    public async Task<ProcessingResult> ConvertAsync(
        string inputPath,
        string outputFormat,
        ImageSettings settings,
        IProgress<double>? progress = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var fileInfo = new FileInfo(inputPath);
            var parsedFormat = ParseMagickFormat(outputFormat);
            var isOutputAnimated = AnimatedFormats.Contains(outputFormat);
            
            var originalExt = fileInfo.Extension;
            var newFileName = fileInfo.Name.Replace(originalExt, $"_converted.{outputFormat.ToLowerInvariant()}");
            var outputPath = Path.Combine(fileInfo.DirectoryName ?? string.Empty, newFileName);

            progress?.Report(0.2);

            await Task.Run(() =>
            {
                // Check if the source is potentially animated by trying to read multiple frames.
                // For non-animated, this will just read 1 frame.
                // ICNS and CUR: Magick.NET cannot read these. Skip info check.
                var isIcns = originalExt.Equals(".icns", StringComparison.OrdinalIgnoreCase);
                var isCurOrIco = originalExt.Equals(".cur", StringComparison.OrdinalIgnoreCase) || originalExt.Equals(".ico", StringComparison.OrdinalIgnoreCase);
                if (!isIcns && !isCurOrIco)
                {
                    var info = new MagickImageInfo(inputPath);
                }
                progress?.Report(0.4);

                if (isOutputAnimated && !isIcns && !isCurOrIco)
                {
                    // Output is animated and input is not a CUR (which breaks collection loaders). We MUST read as a collection.
                    using var collection = new MagickImageCollection(inputPath);
                    if (collection.Count == 0)
                        throw new InvalidOperationException("Failed to read image frames.");

                    foreach (var frame in collection)
                    {
                        frame.Format = parsedFormat;
                        if (LossyFormats.Contains(outputFormat))
                        {
                            frame.Quality = (uint)settings.Quality;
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
                            frame.Resize(geometry);
                        }
                        
                        ApplyFormatSpecificWorkarounds(frame, parsedFormat);
                    }

                    progress?.Report(0.8);
                    
                    if (parsedFormat == MagickFormat.Png && string.Equals(outputFormat, "APNG", StringComparison.OrdinalIgnoreCase)) 
                        collection.Write(outputPath, MagickFormat.Png); // Write APNG
                    else 
                        collection.Write(outputPath, parsedFormat);
                }
                else
                {
                    // Output is static, OR input is ICNS/CUR/ICO (special handling).
                    using var image = new MagickImage();

                    // ICNS: Magick.NET does not support it. Use BrokenEvent.LibIcns -> Bitmap -> PNG stream -> MagickImage.
                    if (isIcns)
                    {
                        var icnsImage = IcnsImageParser.GetImage(inputPath);
                        using var bmp = icnsImage.Bitmap;
                        using var pngStream = new MemoryStream();
                        bmp.Save(pngStream, ImageFormat.Png);
                        pngStream.Position = 0;
                        image.Read(pngStream);
                    }
                    // Magick ReadSettings with FrameIndex fails on malformed CUR/ICO.
                    else if (isCurOrIco)
                    {
                        try 
                        {
                            image.Read(inputPath); // Direct read
                        }
                        catch (MagickException ex) when (ex.Message.Contains("improper image header"))
                        {
                            AppLogger.Info($"[ImageConverter] {inputPath} | Magick.NET rejected header, falling back to WPF IconBitmapDecoder");
                            using var fs = new FileStream(inputPath, FileMode.Open, FileAccess.Read, FileShare.Read);
                            var decoder = BitmapDecoder.Create(fs, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.Default);
                            var frame = decoder.Frames[0];
                            
                            var encoder = new PngBitmapEncoder();
                            encoder.Frames.Add(frame);
                            
                            using var ms = new MemoryStream();
                            encoder.Save(ms);
                            ms.Position = 0;
                            
                            image.Read(ms);
                        }
                    }
                    else 
                    {
                        var readSettings = new MagickReadSettings { FrameIndex = 0, FrameCount = 1 };
                        image.Read(inputPath, readSettings);
                    }
                    
                    image.Format = parsedFormat;

                    if (LossyFormats.Contains(outputFormat))
                    {
                        image.Quality = (uint)settings.Quality;
                    }
                    else if (string.Equals(outputFormat, "PNG", StringComparison.OrdinalIgnoreCase))
                    {
                        // Default to maximum compression for PNG during conversion
                        image.Quality = 9; // Zopfli or Max compression
                    }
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
                            AppLogger.Error($"[ImageConverter] Invalid background color {settings.BackgroundColorHex}", ex);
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

                    ApplyFormatSpecificWorkarounds(image, parsedFormat);

                    progress?.Report(0.8);
                    image.Write(outputPath, parsedFormat);
                }
            }, cancellationToken);

            progress?.Report(1.0);

            var newSize = new FileInfo(outputPath).Length;

            return new ProcessingResult
            {
                Success = true, 
                OutputPath = outputPath, 
                OutputSizeBytes = newSize, 
                ErrorMessage = null
            };
        }
        catch (Exception ex)
        {
            AppLogger.Error($"[ImageConverter] Failed to convert {inputPath} to {outputFormat}", ex);
            return new ProcessingResult
            {
                Success = false, 
                OutputPath = string.Empty, 
                OutputSizeBytes = 0, 
                ErrorMessage = ex.Message
            };
        }
    }

    private static MagickFormat ParseMagickFormat(string inputFormat)
    {
        return inputFormat.ToUpperInvariant() switch
        {
            "JPEG" or "JPG" => MagickFormat.Jpeg,
            "PNG" => MagickFormat.Png,
            "WEBP" => MagickFormat.WebP,
            "AVIF" => MagickFormat.Avif,
            "HEIC" => MagickFormat.Heic,
            "TIFF" or "TIF" => MagickFormat.Tiff,
            "BMP" => MagickFormat.Bmp,
            "TGA" => MagickFormat.Tga,
            "ICO" => MagickFormat.Ico,
            "CUR" => MagickFormat.Cur,
            "GIF" => MagickFormat.Gif,
            "APNG" => MagickFormat.Png, // APNG is stored as PNG with animation tracks in Magick.NET
            _ => throw new NotSupportedException($"Format {inputFormat} is not supported.")
        };
    }

    private static void ApplyFormatSpecificWorkarounds(IMagickImage image, MagickFormat targetFormat)
    {
        if (targetFormat == MagickFormat.Jpeg || targetFormat == MagickFormat.Bmp)
        {
            // JPEG and BMP do not support transparency. Flatten with white background if not fully opaque.
            if (image.HasAlpha)
            {
                image.Alpha(AlphaOption.Remove); // In Magick.NET, this usually relies on the default background color (white).
                image.Alpha(AlphaOption.Off);
            }
        }
        else if (targetFormat == MagickFormat.Ico)
        {
            // Windows icons should ideally be scaled down if they are too large
            if (image.Width > 256 || image.Height > 256)
            {
                image.Resize(new MagickGeometry(256, 256) { IgnoreAspectRatio = false });
            }
        }
    }
}
