namespace Imgo.Models;

/// <summary>
/// Result of an image processing operation (optimization or conversion).
/// </summary>
public sealed class ProcessingResult
{
    /// <summary>Path to the output file.</summary>
    public required string OutputPath { get; init; }

    /// <summary>Size of the output file in bytes.</summary>
    public long OutputSizeBytes { get; init; }

    /// <summary>Whether the operation succeeded.</summary>
    public bool Success { get; init; }

    /// <summary>Error message when the operation failed.</summary>
    public string? ErrorMessage { get; init; }
}
