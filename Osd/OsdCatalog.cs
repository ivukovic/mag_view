namespace MsiMagControl.Osd;

/// <summary>
/// Mirrors the MAG 321CQF E18 on-screen menu. Only controls with a verified standard
/// DDC/CI mapping carry a <see cref="OsdItem.VcpCode"/>; everything else stays visible
/// but read-only, exactly like the OSD entry it represents.
/// </summary>
public static class OsdCatalog
{
    public const byte InputSourceCode = 0x60;

    public static IReadOnlyList<OsdPage> Pages { get; } = BuildPages();

    public static OsdPage ProfilesPage { get; } = new()
    {
        Title = "Profiles",
        Icon = "▤",
        Items = Array.Empty<OsdItem>(),
        IsProfiles = true,
    };

    /// <summary>RGB gain sliders live under Image - Color Temperature - Custom RGB.</summary>
    public static IReadOnlyList<OsdItem> CustomRgbItems { get; } = new[]
    {
        new OsdItem { Name = "Red Gain", Kind = OsdItemKind.Slider, VcpCode = 0x16 },
        new OsdItem { Name = "Green Gain", Kind = OsdItemKind.Slider, VcpCode = 0x18 },
        new OsdItem { Name = "Blue Gain", Kind = OsdItemKind.Slider, VcpCode = 0x1A },
    };

    /// <summary>Every VCP code the app reads at startup.</summary>
    public static IReadOnlyList<byte> ReadCodes { get; } = new byte[]
    {
        0x10, 0x12, 0x14, 0x87, InputSourceCode,
        0x16, 0x18, 0x1A,
        0xCC, 0xE6,
    };

    /// <summary>
    /// Codes stored in a profile. Input Source is excluded so applying a profile cannot
    /// black out the screen; FreeSync is stored for reference but never written back.
    /// </summary>
    public static IReadOnlyList<byte> ProfileCodes { get; } = new byte[]
    {
        0x10, 0x12, 0x16, 0x18, 0x1A, 0x14, 0xCC, 0xE6,
    };

    /// <summary>
    /// Writing RGB gain forces the monitor into Custom color temperature, so Color Temperature
    /// must be applied last or the RGB writes would overwrite it.
    /// </summary>
    public static int ProfileApplyRank(byte code) => code switch
    {
        0x16 or 0x18 or 0x1A => 0,
        0x10 or 0x12 => 1,
        0xCC => 2,
        0x14 => 3,
        _ => 4,
    };

    /// <summary>
    /// The MAG reports Color Temperature as 4–7 but expects 8/5/4/11 on write. Other codes
    /// use the same value on both paths.
    /// </summary>
    public static int ProfileWriteValue(byte code, int value) => code switch
    {
        0x14 => value switch
        {
            4 => 8,     // Cool
            5 => 5,     // Normal
            6 => 4,     // Warm
            7 => 0x0B,  // Custom RGB
            _ => value,
        },
        _ => value,
    };

    /// <summary>FreeSync can be read but the firmware ignores writes to 0xE6.</summary>
    public static bool IsProfileWritable(byte code) => code != 0xE6;

    public static OsdItem? FindByCode(byte code)
        => Pages.SelectMany(page => page.Items).FirstOrDefault(item => item.VcpCode == code)
           ?? CustomRgbItems.FirstOrDefault(item => item.VcpCode == code);

    public static string Describe(byte code) => FindByCode(code)?.Name ?? $"VCP 0x{code:X2}";

    private static IReadOnlyList<OsdPage> BuildPages() => new[]
    {
        new OsdPage
        {
            Title = "Gaming",
            Icon = "◉",
            Items = new[]
            {
                Choices("Game Mode", "RPG", "User", "FPS", "Racing", "RTS", "RPG"),
                Choices("Night Vision", "OFF", "OFF", "Normal", "Strong", "Strongest", "A.I."),
                Toggle("AI Vision", "OFF",
                    "Enabling AI Vision locks MPRT, Brightness, HDCR and Night Vision."),
                Choices("Response Time", "Normal", "Normal", "Fast", "Fastest"),
                Toggle("MPRT", "OFF",
                    "Enabling MPRT locks FreeSync, Brightness, HDCR, PIP/PBP, Screen Size, Response Time and AI Vision."),
                Info("Refresh Rate"),
                Choices("Alarm Clock", "OFF", "OFF", "15:00", "30:00", "45:00", "60:00"),
                Submenu("Smart Crosshair", "Icon", "Color", "Position", "Reset"),
                new OsdItem
                {
                    Name = "FreeSync",
                    Kind = OsdItemKind.Toggle,
                    VcpCode = 0xE6,
                    IsReadOnly = true,
                    StaticValue = "OFF",
                },
                Toggle("HDMI Console Mode", "OFF"),
            },
        },
        new OsdPage
        {
            Title = "Professional",
            Icon = "★",
            Items = new[]
            {
                Choices("Pro Mode", "Office", "Eco", "User", "Anti-Blue", "Movie", "Office", "sRGB"),
                Toggle("Low Blue Light", "OFF"),
                Toggle("HDCR", "OFF"),
                Toggle("MPRT", "OFF",
                    "Enabling MPRT locks FreeSync, Brightness, HDCR, PIP/PBP, Screen Size, Response Time and AI Vision."),
                Choices("Image Enhancement", "OFF", "OFF", "Weak", "Medium", "Strong", "Strongest"),
            },
        },
        new OsdPage
        {
            Title = "Image",
            Icon = "▣",
            Items = new[]
            {
                new OsdItem { Name = "Brightness", Kind = OsdItemKind.Slider, VcpCode = 0x10 },
                new OsdItem { Name = "Contrast", Kind = OsdItemKind.Slider, VcpCode = 0x12 },
                new OsdItem { Name = "Sharpness", Kind = OsdItemKind.Slider, VcpCode = 0x87, DefaultMaximum = 5 },
                new OsdItem
                {
                    Name = "Color Temperature",
                    Kind = OsdItemKind.Choices,
                    VcpCode = 0x14,
                    Options = new[]
                    {
                        new OsdOption { Label = "Cool", Value = 0x08, ReadValue = 4 },
                        new OsdOption { Label = "Normal", Value = 0x05, ReadValue = 5, IsChecked = true },
                        new OsdOption { Label = "Warm", Value = 0x04, ReadValue = 6 },
                        new OsdOption { Label = "Custom RGB", Value = 0x0B, ReadValue = 7, OpensCustomRgb = true },
                    },
                },
                Choices("Screen Size", "Auto", "Auto", "4:3", "16:9", "1:1"),
            },
        },
        new OsdPage
        {
            Title = "Input Source",
            Icon = "⇄",
            Items = new[]
            {
                Input("HDMI 1", 17),
                Input("HDMI 2", 18),
                Input("DP", 15),
                Toggle("Auto Scan", "OFF"),
            },
        },
        new OsdPage
        {
            Title = "PIP/PBP",
            Icon = "▭",
            Note = "Enabling it will affect:\n• Response Time\n• FreeSync\n• MPRT\n• Screen Size\n• HDMI CEC",
            Items = new[]
            {
                new OsdItem { Name = "OFF", Kind = OsdItemKind.Info, StaticValue = "●", IsChecked = true },
                new OsdItem { Name = "PIP", Kind = OsdItemKind.Info, StaticValue = "" },
                new OsdItem { Name = "PBP", Kind = OsdItemKind.Info, StaticValue = "" },
            },
        },
        new OsdPage
        {
            Title = "Settings",
            Icon = "⚙",
            Items = new[]
            {
                new OsdItem
                {
                    Name = "Language",
                    Kind = OsdItemKind.Choices,
                    VcpCode = 0xCC,
                    Options = new[]
                    {
                        new OsdOption { Label = "English", Value = 0x02, ReadValue = 0x02, IsChecked = true },
                        new OsdOption { Label = "简体中文", Value = 0x0D, ReadValue = 0x0D },
                        new OsdOption { Label = "Français", Value = 0x03, ReadValue = 0x03 },
                        new OsdOption { Label = "Deutsch", Value = 0x04, ReadValue = 0x04 },
                        new OsdOption { Label = "Italiano", Value = 0x05, ReadValue = 0x05 },
                        new OsdOption { Label = "Español", Value = 0x0A, ReadValue = 0x0A },
                        new OsdOption { Label = "Русский", Value = 0x09, ReadValue = 0x09 },
                        new OsdOption { Label = "Português", Value = 0x08, ReadValue = 0x08 },
                    },
                },
                Choices("Transparency", "—", "—", "0", "20", "40", "60", "80", "100"),
                Choices("OSD Time out", "10S", "5S", "10S", "15S", "20S", "30S"),
                Choices("Power Button", "Standby", "Standby", "Off"),
                Toggle("Info. On Screen", "OFF"),
                Toggle("HDMI CEC", "OFF"),
                new OsdItem { Name = "Reset", Kind = OsdItemKind.Action, InfoText = "Resets the monitor OSD settings." },
            },
        },
    };

    private static OsdItem Choices(string name, string checkedLabel, params string[] labels) => new()
    {
        Name = name,
        Kind = OsdItemKind.Choices,
        Options = labels.Select(label => new OsdOption { Label = label, IsChecked = label == checkedLabel }).ToArray(),
    };

    private static OsdItem Submenu(string name, params string[] labels) => new()
    {
        Name = name,
        Kind = OsdItemKind.Submenu,
        Options = labels.Select(label => new OsdOption { Label = label }).ToArray(),
    };

    private static OsdItem Toggle(string name, string value, string? info = null) => new()
    {
        Name = name,
        Kind = OsdItemKind.Toggle,
        StaticValue = value,
        InfoText = info,
    };

    private static OsdItem Info(string name) => new()
    {
        Name = name,
        Kind = OsdItemKind.Info,
    };

    private static OsdItem Input(string name, int value) => new()
    {
        Name = name,
        Kind = OsdItemKind.Action,
        VcpCode = InputSourceCode,
        ActionValue = value,
    };
}
