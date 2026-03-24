using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using MuPDF.NET;
using Imgo.Models;

namespace Imgo.Services;

public sealed class PdfConverterService
{
    public bool CanRead(string filePath)
    {
        var ext = Path.GetExtension(filePath).ToUpperInvariant();
        return ext == ".PDF";
    }

    public async Task<ProcessingResult> ConvertAsync(
        string inputPath,
        string outputFormat,
        PdfSettings settings,
        IProgress<double>? progress = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var fileInfo = new System.IO.FileInfo(inputPath);
            var originalExt = fileInfo.Extension;
            var baseName = System.IO.Path.GetFileNameWithoutExtension(inputPath);
            var dir = fileInfo.DirectoryName ?? string.Empty;

            long totalSize = 0;
            string firstOutputPath = string.Empty;

            await Task.Run(() =>
            {
                cancellationToken.ThrowIfCancellationRequested();

                var doc = new Document(inputPath);
                try 
                {
                    if (!doc.IsPDF)
                        throw new InvalidOperationException("Not a valid PDF file.");

                    int totalPages = doc.PageCount;
                    var dpi = settings.MaxDpi ?? 150;

                    for (int i = 0; i < totalPages; i++)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        
                        var page = doc[i];
                        
                        // GetPixmap(matrix: null, dpi: dpi, colorSpace: "RGB", alpha: false)
                        var pixmap = page.GetPixmap(dpi: dpi, colorSpace: "RGB", alpha: false);
                        
                        // Pattern: name_p1.png, name_p2.png...
                        // If only 1 page, we can use "_converted" or "_p1". Let's use suffix for clarity.
                        var suffix = totalPages > 1 ? $"_p{i + 1}" : "_converted";
                        var outputPath = System.IO.Path.Combine(dir, $"{baseName}{suffix}.{outputFormat.ToLowerInvariant()}");
                        
                        pixmap.Save(outputPath);
                        
                        if (i == 0) firstOutputPath = outputPath;
                        if (System.IO.File.Exists(outputPath))
                            totalSize += new System.IO.FileInfo(outputPath).Length;
                            
                        progress?.Report((double)(i + 1) / totalPages);
                    }
                }
                finally 
                {
                    doc.Close();
                }
            }, cancellationToken);

            if (System.IO.File.Exists(firstOutputPath))
            {
                progress?.Report(1.0);
                return new ProcessingResult
                {
                    Success = true,
                    OutputPath = firstOutputPath,
                    OutputSizeBytes = totalSize
                };
            }

            return new ProcessingResult
            {
                Success = false,
                OutputPath = string.Empty,
                ErrorMessage = "Failed to create output images from PDF."
            };
        }
        catch (Exception ex)
        {
            AppLogger.Error($"[PdfConverter] Failed to convert PDF {inputPath}", ex);
            return new ProcessingResult
            {
                Success = false,
                OutputPath = string.Empty,
                ErrorMessage = ex.Message
            };
        }
    }
}
