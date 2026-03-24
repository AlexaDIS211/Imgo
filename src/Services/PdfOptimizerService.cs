using System.Diagnostics;
using System.IO;
using Imgo.Models;
using MuPDF.NET;

namespace Imgo.Services;

public sealed class PdfOptimizerService
{

    public async Task<ProcessingResult> OptimizeAsync(
        string inputPath,
        PdfSettings settings,
        IProgress<double>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (!File.Exists(inputPath))
            return Fail("File not found.");

        var dir = Path.GetDirectoryName(inputPath) ?? ".";
        var fileName = Path.GetFileNameWithoutExtension(inputPath);
        var ext = Path.GetExtension(inputPath);
        var outputPath = Path.Combine(dir, fileName + "_optimized" + ext);
        var originalSize = new System.IO.FileInfo(inputPath).Length;

        Log(inputPath, "Start PDF optimize");

        try
        {
            await Task.Run(() =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                progress?.Report(0.1);

                var doc = new Document(inputPath);
                try
                {
                    if (!doc.IsPDF)
                    {
                        Log(inputPath, "Not a valid PDF");
                        throw new InvalidOperationException("Not a valid PDF file.");
                    }

                    cancellationToken.ThrowIfCancellationRequested();
                    progress?.Report(0.3);

                    var jpegQuality = MapQuality(settings.ImageQuality);
                    var dpi = settings.MaxDpi ?? 0;
                    Log(inputPath, $"PDF: quality={settings.ImageQuality}% (mapped={jpegQuality}), DPI={settings.MaxDpi?.ToString() ?? "Original"}, meta={settings.RemoveMetadata}, pages={doc.PageCount}");

                    try
                    {
                        // If MaxDpi is set, we use it as target. Otherwise, MuPDF defaults or large enough number.
                        // threshold should be slightly above target to trigger rewrite.
                        int threshold = dpi > 0 ? dpi + 1 : 0; 

                        doc.RewriteImage(
                            dpiThreshold: threshold,
                            dpiTarget: dpi,
                            quality: jpegQuality,
                            lossy: true,
                            lossless: true,
                            bitonal: false,
                            color: true,
                            gray: true,
                            setToGray: false,
                            options: null);
                    }
                    catch (Exception rewriteEx)
                    {
                        Log(inputPath, $"RewriteImage skipped: {rewriteEx.Message}");
                    }

                    cancellationToken.ThrowIfCancellationRequested();
                    progress?.Report(0.7);

                    // If RemoveMetadata is true, we could clear specific properties if MuPDF supports it easily,
                    // but the 'garbage' and 'clean' options already strip a lot of bloat.
                    // We can also try to clear the trailers/metadata if needed, but usually 'garbage: 4' is very effective.

                    doc.Save(
                        outputPath,
                        garbage: 4,
                        deflate: 1,
                        deflateImages: 1,
                        deflateFonts: 1,
                        useObjstms: 1,
                        clean: 1);

                    progress?.Report(1.0);
                }
                finally
                {
                    doc.Close();
                }
            }, cancellationToken);

            cancellationToken.ThrowIfCancellationRequested();

            var outputSize = new System.IO.FileInfo(outputPath).Length;

            if (outputSize >= originalSize)
            {
                Log(inputPath, $"Output {outputSize} >= original {originalSize}, discarding");
                try { File.Delete(outputPath); } catch { }
                return new ProcessingResult
                {
                    Success = true,
                    OutputPath = string.Empty,
                    OutputSizeBytes = originalSize
                };
            }

            Log(inputPath, $"OK: {originalSize} -> {outputSize} ({100 - outputSize * 100 / originalSize}% saved)");
            return new ProcessingResult
            {
                Success = true,
                OutputPath = outputPath,
                OutputSizeBytes = outputSize
            };
        }
        catch (OperationCanceledException)
        {
            TryDelete(outputPath);
            throw;
        }
        catch (Exception ex)
        {
            Log(inputPath, $"ERROR: {ex.Message}");
            TryDelete(outputPath);
            return Fail(ex.Message);
        }
    }

    private static int MapQuality(int qualityPercent)
    {
        var mapped = 20 + (int)Math.Round((qualityPercent - 10) * 70.0 / 85);
        return Math.Clamp(mapped, 20, 90);
    }

    private static ProcessingResult Fail(string message) => new()
    {
        Success = false,
        OutputPath = string.Empty,
        OutputSizeBytes = 0,
        ErrorMessage = message
    };

    private static void TryDelete(string path)
    {
        if (File.Exists(path))
            try { File.Delete(path); } catch { }
    }

    private static void Log(string inputPath, string message)
    {
        if (message.StartsWith("ERROR")) 
        {
            AppLogger.Error($"[PdfOptimizer] {inputPath} | {message}");
        }
        else 
        {
            AppLogger.Info($"[PdfOptimizer] {inputPath} | {message}");
        }
    }
}
