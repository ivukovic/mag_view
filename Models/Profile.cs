namespace MsiMagControl.Models;

/// <summary>A named snapshot of the readable picture settings.</summary>
public sealed class Profile
{
    public string Name { get; set; } = "New profile";

    public DateTime SavedAt { get; set; } = DateTime.Now;

    /// <summary>VCP code as an upper-case hex string (for example <c>"10"</c>) to its value.</summary>
    public Dictionary<string, int> Values { get; set; } = new();

    /// <summary>Preset active when the profile was saved, if any.</summary>
    public PresetSelection? Preset { get; set; }
}

/// <summary>A Game Mode / Pro Mode preset, for example <c>("Pro Mode", "Movie")</c>.</summary>
public sealed record PresetSelection(string ItemName, string Label);
