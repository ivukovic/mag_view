namespace MsiMagControl.Osd;

public enum OsdItemKind
{
    Slider,
    Choices,
    Toggle,
    Info,
    Action,
    Submenu,
}

/// <summary>One entry of an OSD submenu (for example a Pro Mode preset).</summary>
public sealed class OsdOption
{
    public required string Label { get; init; }

    /// <summary>VCP value written when the option is chosen, if the mapping is known.</summary>
    public int? Value { get; init; }

    /// <summary>
    /// VCP value the monitor reports for this option. Some firmware uses a different value
    /// space for writes and reads (for example Color Temperature on the MAG 321CQF).
    /// </summary>
    public int? ReadValue { get; init; }

    /// <summary>Marks the value shown as active in the reference OSD.</summary>
    public bool IsChecked { get; init; }

    /// <summary>
    /// Brightness written over DDC/CI when this option is chosen. Used by preset-based
    /// controls (Game Mode, Pro Mode) whose OSD preset maps to brightness/contrast internally.
    /// </summary>
    public int? PresetBrightness { get; init; }

    /// <summary>
    /// Contrast written over DDC/CI when this option is chosen. Used by preset-based
    /// controls (Game Mode, Pro Mode) whose OSD preset maps to brightness/contrast internally.
    /// </summary>
    public int? PresetContrast { get; init; }

    /// <summary>Selecting this option reveals the custom RGB sliders.</summary>
    public bool OpensCustomRgb { get; init; }
}

/// <summary>One row of an OSD page.</summary>
public sealed class OsdItem
{
    public required string Name { get; init; }
    public OsdItemKind Kind { get; init; }

    /// <summary>Standard VCP code when the feature is exposed over DDC/CI.</summary>
    public byte? VcpCode { get; init; }

    /// <summary>VCP value for input-source rows.</summary>
    public int? ActionValue { get; init; }

    /// <summary>
    /// The value can be read over DDC/CI but the monitor ignores writes (for example FreeSync
    /// on the MAG 321CQF). Such rows show a live value but are not interactive.
    /// </summary>
    public bool IsReadOnly { get; init; }

    public IReadOnlyList<OsdOption>? Options { get; init; }

    /// <summary>Value shown for toggles and read-only rows.</summary>
    public string? StaticValue { get; init; }

    public string? InfoText { get; init; }

    public int DefaultMaximum { get; init; } = 100;

    /// <summary>Marks a row as checked in the reference OSD (for example PIP/PBP OFF).</summary>
    public bool IsChecked { get; init; }
}

/// <summary>An OSD page shown in the left navigation.</summary>
public sealed class OsdPage
{
    public required string Title { get; init; }
    public required string Icon { get; init; }
    public required IReadOnlyList<OsdItem> Items { get; init; }
    public string? Note { get; init; }

    /// <summary>The app-specific profiles page, not part of the monitor OSD.</summary>
    public bool IsProfiles { get; init; }
}
