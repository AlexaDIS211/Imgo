namespace Imgo.Models;

/// <summary>
/// DTO for settings persistence. Keys: "Section_Label", values as strings.
/// </summary>
public sealed class PersistedSettings
{
    public Dictionary<string, string> Values { get; set; } = [];
}
