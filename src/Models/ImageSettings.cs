namespace Imgo.Models;

public class ImageSettings
{
    public int Quality { get; set; } = 80;
    public int? MaxWidth { get; set; }
    public int? MaxHeight { get; set; }
    public bool RemoveMetadata { get; set; }
    public string BackgroundColorHex { get; set; } = "";
    public int? MaxFramerate { get; set; }
}
