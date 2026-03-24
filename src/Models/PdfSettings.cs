namespace Imgo.Models;

public class PdfSettings
{
    public int ImageQuality { get; set; } = 80;
    public int? MaxDpi { get; set; }
    public bool RemoveMetadata { get; set; }
}
