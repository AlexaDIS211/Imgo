namespace Imgo.Models;

public class MediaFile
{
    public required string FilePath { get; init; }
    public required string FileName { get; init; }
    public long FileSize { get; init; }
}
