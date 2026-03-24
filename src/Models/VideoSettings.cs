namespace Imgo.Models;

public class VideoSettings
{
    public int Quality { get; set; } = 80;
    public string CompressionPreset { get; set; } = "Balanced"; // Fast, Balanced, Thorough, Maximum
    public bool RemoveMetadata { get; set; }
    public int? MaxHeight { get; set; }
    public int? Framerate { get; set; }
    public bool RemoveAudio { get; set; }
    public int AudioBitrate { get; set; } = 128;
}
