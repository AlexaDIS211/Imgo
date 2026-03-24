using System;
using System.Collections.Generic;
using System.Linq;

namespace Imgo.Models;

/// <summary>
/// Defines which formats can be converted to which other formats.
/// </summary>
public static class FormatMapper
{
    // Raster/Image formats supported as conversion targets (CUR excluded - conversion to CUR fails)
    private static readonly string[] ImageFormats = ["JPEG", "PNG", "WebP", "AVIF", "TIFF", "BMP", "TGA", "ICO"];

    // Icon formats (read via BrokenEvent.LibIcns or system; convert to ImageFormats)
    private static readonly string[] IconInputFormats = ["ICNS"];
    
    // Animation formats
    private static readonly string[] AnimationFormats = ["GIF", "APNG", "WebP"];

    // Raw/PSD formats
    private static readonly string[] RawFormats = ["PSD", "CR2", "NEF", "ARW", "DNG"];

    // Video formats supported by FFmpeg
    private static readonly string[] VideoFormats = ["MP4", "WEBM", "MKV", "MOV", "AVI", "WMV", "FLV"];

    // Document / Vector formats
    private static readonly string[] DocumentFormats = ["PDF", "SVG"];

    /// <summary>
    /// Returns the list of available target formats for a given source extension.
    /// Extension should be without dot (e.g. "PNG", "MP4"). Case-insensitive.
    /// </summary>
    public static IReadOnlyList<string> GetAvailableTargetFormats(string sourceExtension)
    {
        var ext = sourceExtension?.ToUpperInvariant() ?? string.Empty;

        // Map alternative extensions to standard ones
        if (ext == "JPG") ext = "JPEG";
        if (ext == "TIF") ext = "TIFF";

        // 1. From Images / Animation / RAW / ICNS / CUR -> Any Image or Animation format (CUR read-only as source)
        if (ImageFormats.Any(f => f.Equals(ext, StringComparison.OrdinalIgnoreCase)) || 
            AnimationFormats.Any(f => f.Equals(ext, StringComparison.OrdinalIgnoreCase)) || 
            RawFormats.Any(f => f.Equals(ext, StringComparison.OrdinalIgnoreCase)) ||
            IconInputFormats.Any(f => f.Equals(ext, StringComparison.OrdinalIgnoreCase)) ||
            ext.Equals("CUR", StringComparison.OrdinalIgnoreCase))
        {
            return ImageFormats.Union(AnimationFormats).Distinct().ToList();
        }

        // 2. From Video -> Any Video or Animation format
        if (VideoFormats.Any(f => f.Equals(ext, StringComparison.OrdinalIgnoreCase)))
        {
            return VideoFormats.Union(AnimationFormats).Distinct().ToList();
        }

        // 3. From PDF / SVG -> Any Image format
        if (DocumentFormats.Any(f => f.Equals(ext, StringComparison.OrdinalIgnoreCase)))
        {
             return ImageFormats.ToList();
        }

        return Array.Empty<string>();
    }
}
