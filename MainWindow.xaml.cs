using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Brush = System.Windows.Media.Brush;
using Brushes = System.Windows.Media.Brushes;
using MsiMagControl.Models;
using MsiMagControl.Osd;
using MsiMagControl.Services;
using Forms = System.Windows.Forms;

namespace MsiMagControl;

public partial class MainWindow : Window
{
    // Theme brushes are resolved from the application resources so the UI follows the Windows palette.
    private static Brush TextMain => Resource("ThemeText", Brushes.White);
    private static Brush TextMuted => Resource("ThemeTextSecondary", Brushes.LightGray);
    private static Brush TextDim => Resource("ThemeTextDisabled", Brushes.Gray);
    private static Brush Accent => Resource("ThemeAccent", Brushes.DodgerBlue);
    private static Brush RowSelected => Resource("ThemeSelected", Brushes.SteelBlue);
    private static Brush Success => Resource("ThemeSuccess", Brushes.LightGreen);
    private static Brush Warning => Resource("ThemeWarning", Brushes.Orange);
    private static Brush Border => Resource("ThemeBorder", Brushes.Gray);
    private static Brush Surface => Resource("ThemeSurface", Brushes.Black);
    private static Brush SurfaceAlt => Resource("ThemeSurfaceAlt", Brushes.Black);
    private static Brush Control => Resource("ThemeControl", Brushes.Black);

    private readonly DdcService _ddc = new();
    private readonly ProfileStore _profileStore = new();
    private readonly List<Profile> _profiles = new();
    private readonly Dictionary<byte, int> _values = new();
    private readonly Dictionary<byte, int> _maximums = new();
    private readonly List<RowVisual> _rowVisuals = new();
    private readonly DispatcherTimer _writeTimer = new() { Interval = TimeSpan.FromMilliseconds(170) };

    private Forms.NotifyIcon? _tray;
    private OsdPage? _currentPage;
    private OsdItem? _selectedItem;
    private byte _pendingCode;
    private int _pendingValue;
    private bool _suppressSliderEvents;
    private bool _exitRequested;
    private bool _allowClose;
    // Only one preset can be active: applying a Gaming preset clears Professional and vice versa.
    private PresetSelection? _presetSelection;

    public MainWindow()
    {
        InitializeComponent();

        SourceInitialized += (_, _) => AppTheme.TintTitleBar(this);

        _writeTimer.Tick += WriteTimer_Tick;
        SetupTray();

        Closing += MainWindow_Closing;
        if (Application.Current is not null)
        {
            Application.Current.SessionEnding += (_, _) =>
            {
                _exitRequested = true;
                _allowClose = true;
            };
        }

        // Shown again after a restart while Brightness/Contrast still match it.
        _presetSelection = _profileStore.LoadLastPreset();

        // Resolution, refresh rate and HDR change when Windows display settings change.
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged += (_, _) => Dispatcher.BeginInvoke(UpdateDisplayHeader);

        Loaded += async (_, _) =>
        {
            UpdateDisplayHeader();
            LoadProfiles();
            ShowPage(OsdCatalog.Pages[0]);
            await ConnectAndReadAsync();
        };
    }

    private static Brush Resource(string key, Brush fallback) =>
        Application.Current?.TryFindResource(key) as Brush ?? fallback;

    // ---------------------------------------------------------------- connection

    private async Task ConnectAndReadAsync()
    {
        SetStatus(LocalizationService.T("Status.Connecting"));

        try
        {
            bool connected = await Task.Run(_ddc.Connect);
            UpdateConnectionUi();

            if (!connected)
            {
                SetStatus(LocalizationService.T("Status.NoMonitor"));
                return;
            }

            await ReadAllAsync();
            SetStatus(string.Format(LocalizationService.T("Status.ConnectedTo"), _ddc.SelectedName));
        }
        catch (Exception exception)
        {
            UpdateConnectionUi();
            SetStatus(string.Format(LocalizationService.T("Status.DdcError"), exception.Message));
        }
    }

    private async Task ReadAllAsync()
    {
        if (!_ddc.IsConnected) return;

        try
        {
            byte[] codes = OsdCatalog.ReadCodes.ToArray();
            var readings = await Task.Run(() =>
                codes.Select(code => (Code: code, Reading: _ddc.Read(code))).ToArray());

            foreach ((byte code, VcpReading? reading) in readings)
            {
                if (reading is not { } value) continue;

                _values[code] = value.Current;
                if (value.Maximum > 0)
                {
                    _maximums[code] = value.Maximum;
                }
            }

            // Initialize UI language from the monitor's OSD language (VCP 0xCC).
            if (_values.TryGetValue(0xCC, out int langCode))
            {
                LocalizationService.Set(LocalizationService.CodeToCulture((byte)langCode));
            }

            ApplyLocalization();

            UpdateHeaderValues();
            RefreshCurrentPage();
        }
        catch (Exception exception)
        {
            SetStatus(string.Format(LocalizationService.T("Status.ReadError"), exception.Message));
        }
    }

    private void UpdateConnectionUi()
    {
        bool connected = _ddc.IsConnected;
        ConnectionText.Text = connected ? $"● {LocalizationService.T("Status.Connected")}" : $"● {LocalizationService.T("Status.NotConnected")}";
        ConnectionText.Foreground = connected ? Success : Warning;
        ConnectionText.ToolTip = connected ? _ddc.SelectedName : null;
        ConnectionText.Visibility = connected ? Visibility.Collapsed : Visibility.Visible;
        ReconnectButton.Visibility = connected ? Visibility.Collapsed : Visibility.Visible;

        MonitorButton.Visibility = _ddc.Monitors.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
        MonitorButton.Content = $"{LocalizationService.T("Btn.Monitor")} {_ddc.SelectedIndex + 1}/{_ddc.Monitors.Count} ▾";
    }

    private void UpdateDisplayHeader()
    {
        DisplayInfo.DisplayMode? mode = DisplayInfo.TryGetPrimaryMode();
        ResolutionText.Text = mode is { } display
            ? $"{display.Width} × {display.Height}"
            : "—";
        RefreshText.Text = mode is { RefreshHz: > 0 } refresh
            ? $"{refresh.RefreshHz} Hz"
            : "—";

        // HDR is not exposed over DDC/CI; Windows knows whether it sends an HDR signal.
        HdrText.Text = DisplayInfo.TryGetPrimaryHdr() switch
        {
            true => "ON",
            false => "OFF",
            null => "—",
        };

        UpdateHeaderValues();
    }

    private void UpdateHeaderValues()
    {
        InputText.Text = _values.TryGetValue(OsdCatalog.InputSourceCode, out int input)
            ? InputName(input)
            : "—";

        // The monitor's real preset is not readable over DDC/CI. A preset the app applied is
        // shown as is; otherwise a preset whose Brightness/Contrast pair is unique is shown
        // as a guess with "?". Shared pairs (70/70) stay unknown.
        (string mode, string preset) = CurrentPreset() is { } current ? (current.ItemName, current.Label)
            : GuessPreset() is { } guess ? (guess.ItemName, $"{guess.Label}?")
            : ("Pro Mode", "—");

        HeaderProMode.Text = LocalizationService.T(mode == "Game Mode" ? "Header.GameMode" : "Header.ProMode");
        ProModeText.Text = preset;

        // Footer: Brightness, Contrast, Color Temperature.
        BrightnessText.Text = _values.TryGetValue(0x10, out int brightness) ? brightness.ToString() : "—";
        ContrastText.Text = _values.TryGetValue(0x12, out int contrast) ? contrast.ToString() : "—";
        ColorTempText.Text = GetColorTempLabel();

        // FreeSync comes from VCP 0xE6, which is read at startup.
        FreeSyncText.Text = _values.TryGetValue(0xE6, out int freeSync)
            ? (freeSync != 0 ? "ON" : "OFF")
            : "—";
    }

    /// <summary>
    /// The preset the app last applied for <paramref name="itemName"/>, as long as the live
    /// Brightness/Contrast still equal its pair. Several presets share a pair (70/70), so the
    /// active preset cannot be inferred from the monitor; a later slider change or an OSD
    /// change clears it.
    /// </summary>
    /// <summary>
    /// The only preset whose measured Brightness/Contrast pair equals the live values, or null
    /// when none or several match. A guess: a manual pair can coincide with a preset.
    /// </summary>
    private (string ItemName, string Label)? GuessPreset()
    {
        if (!_values.TryGetValue(0x10, out int brightness) || !_values.TryGetValue(0x12, out int contrast))
        {
            return null;
        }

        var matches = OsdCatalog.Pages
            .SelectMany(page => page.Items)
            .Where(HasPresetOptions)
            .SelectMany(item => item.Options!
                .Where(option => option.PresetBrightness == brightness && option.PresetContrast == contrast)
                .Select(option => (item.Name, option.Label)))
            .ToList();

        return matches.Count == 1 ? matches[0] : null;
    }

    private string? ActivePreset(string itemName)
    {
        if (_presetSelection is not { } selection || selection.ItemName != itemName) return null;
        string label = selection.Label;

        OsdOption? option = OsdCatalog.Pages
            .SelectMany(page => page.Items)
            .FirstOrDefault(item => item.Name == itemName)?
            .Options?.FirstOrDefault(candidate => candidate.Label == label);

        return option is { PresetBrightness: int brightness, PresetContrast: int contrast }
            && _values.TryGetValue(0x10, out int liveBrightness) && liveBrightness == brightness
            && _values.TryGetValue(0x12, out int liveContrast) && liveContrast == contrast
            ? label
            : null;
    }

    private string GetColorTempLabel()
    {
        if (!_values.TryGetValue(0x14, out int value)) return "—";
        return value switch
        {
            4 => LocalizationService.T("Osd.Cool"),
            5 => LocalizationService.T("Osd.Normal"),
            6 => LocalizationService.T("Osd.Warm"),
            7 => LocalizationService.T("Osd.Custom RGB"),
            _ => value.ToString(),
        };
    }

    private static string InputName(int value) => value switch
    {
        15 => "DP",
        17 => "HDMI 1",
        18 => "HDMI 2",
        _ => "AUTO",
    };

    // ---------------------------------------------------------------- navigation

    private void ShowPage(OsdPage page)
    {
        _currentPage = page;
        _selectedItem = null;
        _rowVisuals.Clear();
        ItemsPanel.Children.Clear();
        DetailPanel.Children.Clear();

        BuildNav();

        if (page.IsProfiles)
        {
            ScrollHint.Visibility = Visibility.Collapsed;
            BuildProfilesPage();
        }
        else
        {
            foreach (OsdItem item in page.Items)
            {
                ItemsPanel.Children.Add(BuildItemRow(item));
            }

            ScrollHint.Visibility = page.Items.Count >= 7 ? Visibility.Visible : Visibility.Collapsed;

            if (page.Items.Count > 0)
            {
                OsdItem initial = page.Items.FirstOrDefault(item =>
                    item.Kind == OsdItemKind.Action
                    && item.VcpCode == OsdCatalog.InputSourceCode
                    && item.ActionValue is int input
                    && _values.TryGetValue(OsdCatalog.InputSourceCode, out int active)
                    && active == input) ?? page.Items[0];

                SelectItem(initial);
            }
        }

        ItemsScroll.ScrollToTop();
        DetailScroll.ScrollToTop();

        UpdateHeaderValues();
    }

    private void BuildNav()
    {
        NavPanel.Children.Clear();
        IEnumerable<OsdPage> pages = OsdCatalog.Pages.Append(OsdCatalog.ProfilesPage);

        foreach (OsdPage page in pages)
        {
            bool active = ReferenceEquals(page, _currentPage);

            var button = new Button
            {
                Style = (Style)FindResource(active ? "NavButtonActive" : "NavButton"),
                Height = 42,
                Margin = new Thickness(0, 1, 0, 1),
                Tag = page,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
            };

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(28) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var icon = new TextBlock
            {
                Text = page.Icon,
                FontSize = 15,
                Foreground = active ? Accent : TextMuted,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            };
            grid.Children.Add(icon);

            string titleText = LocalizationService.T("Page." + page.Title);
            if (active)
            {
                if (page.Title == "Gaming" && ActivePreset("Game Mode") is { } gamePreset)
                {
                    titleText += $" • {gamePreset}";
                }
                else if (page.Title == "Professional" && ActivePreset("Pro Mode") is { } proPreset)
                {
                    titleText += $" • {proPreset}";
                }
            }

            var title = new TextBlock
            {
                Text = titleText,
                FontSize = 14,
                Foreground = active ? TextMain : TextMuted,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(8, 0, 8, 0),
            };
            Grid.SetColumn(title, 1);
            grid.Children.Add(title);

            button.Content = grid;
            button.Click += (_, _) => ShowPage(page);
            NavPanel.Children.Add(button);
        }
    }

    private void ApplyLocalization()
    {
        Title = LocalizationService.T("App.Title");
        HeaderProMode.Text = LocalizationService.T("Header.ProMode");
        HeaderFreeSync.Text = LocalizationService.T("Header.FreeSync");
        HeaderHdr.Text = LocalizationService.T("Header.HDR");
        HeaderInput.Text = LocalizationService.T("Header.Input");
        LegendDdc.Text = LocalizationService.T("Legend.Ddc");
        LegendReadOnly.Text = LocalizationService.T("Legend.ReadOnly");
        LegendUnavailable.Text = LocalizationService.T("Legend.Unavailable");
        ReconnectButton.Content = LocalizationService.T("Btn.Reconnect");
        BrightnessLabel.Text = LocalizationService.T("Osd.Brightness") + ": ";
        ContrastLabel.Text = LocalizationService.T("Osd.Contrast") + ": ";
        ColorTempLabel.Text = LocalizationService.T("Osd.Color Temperature") + ": ";

        StatusText.Text = LocalizationService.T("Status.Ready");

        BuildNav();
        RefreshCurrentPage();
    }

    // ---------------------------------------------------------------- rows

    private sealed record RowVisual(
        OsdItem Item,
        Button Button,
        TextBlock Check,
        TextBlock ValueLabel,
        TextBlock NameLabel,
        TextBlock Status,
        Border? Badge);

    private Button BuildItemRow(OsdItem item)
    {
        var button = new Button
        {
            Style = (Style)FindResource("RowButton"),
            Height = 38,
            Margin = new Thickness(0, 1, 0, 1),
            Tag = item,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
        };

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var check = new TextBlock
        {
            Text = string.Empty,
            FontSize = 13,
            Foreground = TextMain,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        grid.Children.Add(check);

        var name = new TextBlock
        {
            Text = LocalizationService.T("Osd." + item.Name),
            FontSize = 14,
            Foreground = TextMuted,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(10, 0, 12, 0),
        };
        Grid.SetColumn(name, 1);
        grid.Children.Add(name);

        // Status glyph: ● live over DDC/CI, › opens a submenu, ✕ display-only.
        var status = new TextBlock
        {
            Text = string.Empty,
            FontSize = 12,
            Foreground = TextDim,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 8, 0),
        };
        Grid.SetColumn(status, 2);
        grid.Children.Add(status);

        var value = new TextBlock
        {
            Text = GetItemValue(item),
            FontSize = 12,
            Foreground = TextDim,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = item.Kind == OsdItemKind.Toggle
                ? new Thickness(0)
                : new Thickness(0, 0, 12, 0),
        };

        Border? badge = null;
        if (item.Kind == OsdItemKind.Toggle)
        {
            badge = new Border
            {
                BorderBrush = Border,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(2),
                Padding = new Thickness(5, 1, 5, 1),
                Margin = new Thickness(0, 0, 12, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Child = value,
            };
            Grid.SetColumn(badge, 3);
            grid.Children.Add(badge);
        }
        else
        {
            Grid.SetColumn(value, 3);
            grid.Children.Add(value);
        }

        button.Content = grid;
        button.Click += (_, _) => SelectItem(item);

        var visual = new RowVisual(item, button, check, value, name, status, badge);
        UpdateRowStatus(visual);
        _rowVisuals.Add(visual);
        return button;
    }

    private bool IsDdcReadable(OsdItem item) =>
        item.VcpCode is byte code
        && item.Kind != OsdItemKind.Submenu
        && _values.ContainsKey(code);

    private bool IsDdcWritable(OsdItem item) =>
        (item.VcpCode is byte code
            && item.Kind != OsdItemKind.Submenu
            && _values.ContainsKey(code)   // must have been read from the monitor before it is written
            && !item.IsReadOnly)
        || HasPresetOptions(item);

    private static bool HasPresetOptions(OsdItem item) =>
        item.Kind == OsdItemKind.Choices
        && item.Options is { Count: > 0 }
        && item.Options.Any(option => option.PresetBrightness is not null && option.PresetContrast is not null);

    private bool IsPresetSelected(OsdItem item) =>
        HasPresetOptions(item) && ActivePreset(item.Name) is not null;

    /// <summary>
    /// Keeps the row marker honest: ● writable over DDC/CI, ○ readable but read-only,
    /// › opens a submenu, ✕ not exposed by the monitor.
    /// </summary>
    private void UpdateRowStatus(RowVisual visual)
    {
        bool submenu = visual.Item.Kind == OsdItemKind.Submenu;
        bool readable = IsDdcReadable(visual.Item);
        bool writable = IsDdcWritable(visual.Item);

        visual.Status.Text = submenu ? "›" : writable ? "●" : readable ? "○" : "✕";
        visual.Status.Foreground = submenu ? TextMuted : writable ? Accent : readable ? TextMuted : TextDim;
        visual.NameLabel.Foreground = writable || readable || submenu ? TextMain : TextMuted;

        if (visual.Item.Kind == OsdItemKind.Toggle)
        {
            bool on = visual.ValueLabel.Text == "ON";
            visual.ValueLabel.Foreground = readable ? (on ? Accent : TextMuted) : TextDim;

            if (visual.Badge is not null)
            {
                visual.Badge.BorderBrush = readable ? (on ? Accent : Border) : Border;
            }
        }
        else
        {
            visual.ValueLabel.Foreground = writable || readable ? TextMain : TextDim;
        }

        visual.Button.Opacity = writable || readable || submenu ? 1.0 : 0.82;
        visual.Button.ToolTip = !writable
            ? (submenu
                ? null
                : (readable
                    ? "Read-only over DDC/CI — the value is read from the monitor but writes are ignored"
                    : "Not available over DDC/CI — shown for reference"))
            : (IsDdcReadable(visual.Item)
                ? null
                : "Applies the preset by writing Brightness and Contrast over DDC/CI");

        visual.Check.Text = visual.Item.IsChecked || IsPresetSelected(visual.Item) ? "✓" : string.Empty;
    }

    private string GetItemValue(OsdItem item) => item.Kind switch
    {
        OsdItemKind.Slider when item.VcpCode is byte code
            => _values.TryGetValue(code, out int current)
                ? current.ToString(CultureInfo.InvariantCulture)
                : "—",
        OsdItemKind.Choices when HasPresetOptions(item) && item.Options is { Count: > 0 }
            => ActivePreset(item.Name) ?? "—",
        OsdItemKind.Choices when item.VcpCode is byte code && item.Options is { Count: > 0 }
            => _values.TryGetValue(code, out int current)
                ? item.Options.FirstOrDefault(option => option.ReadValue == current)?.Label
                    ?? current.ToString(CultureInfo.InvariantCulture)
                : item.Options.FirstOrDefault(option => option.IsChecked)?.Label ?? string.Empty,
        OsdItemKind.Choices => item.Options?.FirstOrDefault(option => option.IsChecked)?.Label ?? string.Empty,
        OsdItemKind.Toggle when item.VcpCode is byte code
            => _values.TryGetValue(code, out int toggle)
                ? (toggle != 0 ? "ON" : "OFF")
                : item.StaticValue ?? "OFF",
        OsdItemKind.Toggle => item.StaticValue ?? "OFF",
        _ => string.Empty,
    };

    private void SelectItem(OsdItem item)
    {
        _selectedItem = item;

        foreach (RowVisual visual in _rowVisuals)
        {
            bool selected = ReferenceEquals(visual.Item, item);
            visual.Button.Background = selected ? RowSelected : Brushes.Transparent;
            visual.Check.Text = visual.Item.IsChecked || IsPresetSelected(visual.Item) ? "✓" : string.Empty;
        }

        BuildDetail(item);
    }

    private void RefreshCurrentPage()
    {
        if (_currentPage is null) return;

        if (_currentPage.IsProfiles)
        {
            BuildProfilesPage();
            return;
        }

        foreach (RowVisual visual in _rowVisuals)
        {
            visual.NameLabel.Text = LocalizationService.T("Osd." + visual.Item.Name);
            visual.ValueLabel.Text = GetItemValue(visual.Item);
            UpdateRowStatus(visual);
        }

        UpdateHeaderValues();

        // Rebuild the navigation so the active preset shows next to the page title.
        BuildNav();

        if (_selectedItem is not null)
        {
            BuildDetail(_selectedItem);
        }
    }

    // ---------------------------------------------------------------- detail

    private void BuildDetail(OsdItem item)
    {
        DetailPanel.Children.Clear();

        AddDetailTitle(LocalizationService.T("Osd." + item.Name));

        switch (item.Kind)
        {
            case OsdItemKind.Slider:
                AddSliderBlock(item);
                break;

            case OsdItemKind.Choices:
            case OsdItemKind.Submenu:
                AddOptions(item);
                break;

            case OsdItemKind.Action:
                AddActionDetail(item);
                break;

            default:
                // Readable toggles show the value read from the monitor, even when writes are ignored.
                if (item.Kind == OsdItemKind.Toggle && IsDdcReadable(item))
                {
                    AddStaticValue(GetItemValue(item));

                    if (!IsDdcWritable(item))
                    {
                        AddReadOnlyNote();
                    }

                    break;
                }

                if (!string.IsNullOrWhiteSpace(item.StaticValue) && item.StaticValue != "●")
                {
                    AddStaticValue(item.StaticValue);
                }

                if (!string.IsNullOrWhiteSpace(item.InfoText))
                {
                    DetailPanel.Children.Add(new TextBlock
                    {
                        Text = item.InfoText,
                        FontSize = 11,
                        Foreground = TextMuted,
                        TextWrapping = TextWrapping.Wrap,
                        Margin = new Thickness(0, 0, 0, 10),
                    });
                }

                if (_currentPage?.Title != "PIP/PBP")
                {
                    AddUnsupportedNote();
                }
                break;
        }

        if (_currentPage?.Note is not null)
        {
            DetailPanel.Children.Add(BuildNote(_currentPage.Note));
        }
    }

    private void AddDetailTitle(string text)
    {
        DetailPanel.Children.Add(new TextBlock
        {
            Text = text,
            FontSize = 20,
            FontWeight = FontWeights.SemiBold,
            Foreground = TextMain,
            Margin = new Thickness(0, 0, 0, 14),
        });
    }

    private void AddOptions(OsdItem item)
    {
        byte? code = item.VcpCode;
        int? live = code is byte vcpCode && _values.TryGetValue(vcpCode, out int current)
            ? current
            : null;

        foreach (OsdOption option in item.Options ?? Array.Empty<OsdOption>())
        {
            bool customRgb = option.OpensCustomRgb;
            bool hasPreset = option.PresetBrightness is not null && option.PresetContrast is not null;
            bool writable = (code is not null && option.Value is not null) || hasPreset;
            bool enabled = writable || customRgb;
            bool selected = hasPreset
                ? ActivePreset(item.Name) == option.Label
                : live is int value && option.ReadValue is int readValue
                    ? readValue == value
                    : option.IsChecked;

            var button = new Button
            {
                Style = (Style)FindResource("OptionButton"),
                Height = 34,
                Margin = new Thickness(0, 1, 0, 1),
                IsEnabled = enabled,
                Opacity = enabled ? 1 : (selected ? 0.95 : 0.7),
                Background = selected ? RowSelected : Brushes.Transparent,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
            };

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var check = new TextBlock
            {
                Text = selected ? "✓" : string.Empty,
                FontSize = 13,
                Foreground = TextMain,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            };
            grid.Children.Add(check);

            var label = new TextBlock
            {
                Text = LocalizationService.TO(option.Label),
                FontSize = 13,
                Foreground = selected ? TextMain : TextMuted,
                VerticalAlignment = VerticalAlignment.Center,
            };
            Grid.SetColumn(label, 1);
            grid.Children.Add(label);

            var status = new TextBlock
            {
                Text = customRgb ? "›" : writable ? "●" : "✕",
                FontSize = 11,
                Foreground = customRgb ? TextMuted : writable ? Accent : TextDim,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(8, 0, 4, 0),
            };
            Grid.SetColumn(status, 2);
            grid.Children.Add(status);

            button.Content = grid;

            if (code is byte target && option.Value is int writeValue)
            {
                button.Click += async (_, _) =>
                {
                    bool ok = await WriteChoiceAsync(target, writeValue, option.Label);
                    if (ok && customRgb)
                    {
                        ShowCustomRgbDetail();
                    }
                };
            }
            else if (customRgb)
            {
                button.Click += (_, _) => ShowCustomRgbDetail();
            }
            else if (hasPreset && option.PresetBrightness is int presetBrightness && option.PresetContrast is int presetContrast)
            {
                button.Click += async (_, _) =>
                {
                    await ApplyPresetAsync(item.Name, presetBrightness, presetContrast, option.Label);
                };
            }

            DetailPanel.Children.Add(button);
        }

        if (item.Options is { Count: > 0 } && code is null && !HasPresetOptions(item))
        {
            AddUnsupportedNote();
        }
    }

    private async Task ApplyPresetAsync(string itemName, int brightness, int contrast, string label)
    {
        if (!_ddc.IsConnected)
        {
            SetStatus(LocalizationService.T("Status.NotConnectedWrite"));
            return;
        }

        // DDC/CI cannot switch the monitor's preset: 0xDC, 0x14 and the RGB gains stay unchanged
        // across every OSD preset. Only the measured Brightness/Contrast pair is reachable, so this
        // writes that pair; preset-internal effects (Low Blue Light, HDCR) are not applied.
        await WriteAsync(0x10, brightness);
        await WriteAsync(0x12, contrast);

        RememberPreset(new PresetSelection(itemName, label));
        RefreshCurrentPage();
    }

    private void RememberPreset(PresetSelection preset)
    {
        _presetSelection = preset;
        _profileStore.SaveLastPreset(preset);
    }

    private PresetSelection? CurrentPreset() =>
        ActivePreset("Game Mode") is { } game ? new PresetSelection("Game Mode", game)
        : ActivePreset("Pro Mode") is { } pro ? new PresetSelection("Pro Mode", pro)
        : null;

    private void ShowCustomRgbDetail()
    {
        DetailPanel.Children.Clear();

        AddDetailTitle(LocalizationService.T("Detail.CustomRgb.Title"));
        DetailPanel.Children.Add(new TextBlock
        {
            Text = LocalizationService.T("Detail.CustomRgb.Text"),
            FontSize = 11,
            Foreground = TextMuted,
            Margin = new Thickness(0, 0, 0, 12),
        });

        foreach (OsdItem item in OsdCatalog.CustomRgbItems)
        {
            AddSliderBlock(item, showName: true);
        }
    }

    private void AddSliderBlock(OsdItem item, bool showName = false)
    {
        byte? code = item.VcpCode;
        int maximum = SliderMaximum(item);
        int current = code is byte value && _values.TryGetValue(value, out int stored)
            ? Math.Clamp(stored, 0, maximum)
            : 0;

        if (showName)
        {
            DetailPanel.Children.Add(new TextBlock
            {
                Text = LocalizationService.T("Osd." + item.Name),
                FontSize = 11,
                Foreground = TextMuted,
                Margin = new Thickness(0, 8, 0, 2),
            });
        }

        var row = new Grid { Margin = new Thickness(0, showName ? 0 : 6, 0, 8) };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(46) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        bool writable = IsDdcWritable(item);

        var valueLabel = new TextBlock
        {
            Text = current.ToString(CultureInfo.InvariantCulture),
            FontSize = 15,
            Foreground = writable ? TextMain : TextDim,
            VerticalAlignment = VerticalAlignment.Center,
        };
        row.Children.Add(valueLabel);

        var slider = new Slider
        {
            Style = (Style)FindResource("OsdSlider"),
            Minimum = 0,
            Maximum = maximum,
            Value = current,
            IsEnabled = writable,
            IsMoveToPointEnabled = true,
            SmallChange = 1,
            LargeChange = Math.Max(1, maximum / 10),
        };
        Grid.SetColumn(slider, 1);
        row.Children.Add(slider);

        _suppressSliderEvents = true;
        slider.ValueChanged += (_, eventArgs) =>
        {
            int newValue = (int)Math.Round(eventArgs.NewValue);
            valueLabel.Text = newValue.ToString(CultureInfo.InvariantCulture);

            if (_suppressSliderEvents || code is not byte vcp) return;

            _values[vcp] = newValue;
            ScheduleWrite(vcp, newValue);
        };
        _suppressSliderEvents = false;

        DetailPanel.Children.Add(row);

        if (code is null)
        {
            AddUnsupportedNote();
        }
    }

    private int SliderMaximum(OsdItem item)
    {
        if (item.VcpCode is byte code && _maximums.TryGetValue(code, out int maximum) && maximum > 0)
        {
            return maximum;
        }

        return item.DefaultMaximum > 0 ? item.DefaultMaximum : 100;
    }

    private void AddActionDetail(OsdItem item)
    {
        if (item.VcpCode != OsdCatalog.InputSourceCode || item.ActionValue is not int input)
        {
            AddUnsupportedNote();
            return;
        }

        bool active = _values.TryGetValue(OsdCatalog.InputSourceCode, out int current) && current == input;

        DetailPanel.Children.Add(new TextBlock
        {
            Text = active
                ? "This input is currently active."
                : $"Switch the monitor to {item.Name}?",
            FontSize = 12,
            Foreground = active ? Success : TextMuted,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 12),
        });

        var button = new Button
        {
            Style = (Style)FindResource("ActionButton"),
            Content = active ? LocalizationService.T("Btn.ActiveInput") : string.Format(LocalizationService.T("Btn.SwitchTo"), item.Name),
            IsEnabled = !active && _ddc.IsConnected,
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        button.Click += async (_, _) => await SwitchInputAsync(item, button);
        DetailPanel.Children.Add(button);

        DetailPanel.Children.Add(new TextBlock
        {
            Text = LocalizationService.T("Msg.InputSwitchInfo"),
            FontSize = 10,
            Foreground = TextDim,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 12, 0, 0),
        });
    }

    private async Task SwitchInputAsync(OsdItem item, Button button)
    {
        if (item.ActionValue is not int input) return;

        button.IsEnabled = false;

        try
        {
            bool ok = await Task.Run(() => _ddc.TrySet(OsdCatalog.InputSourceCode, input));

            if (ok)
            {
                _values[OsdCatalog.InputSourceCode] = input;
                UpdateHeaderValues();
                SetStatus(string.Format(LocalizationService.T("Status.InputSwitched"), item.Name));
            }
            else
            {
                SetStatus(string.Format(LocalizationService.T("Status.InputRejected"), item.Name));
            }
        }
        catch (Exception exception)
        {
            SetStatus(string.Format(LocalizationService.T("Status.InputFailed"), item.Name, exception.Message));
        }

        RefreshCurrentPage();
    }

    private void AddStaticValue(string value)
    {
        DetailPanel.Children.Add(new TextBlock
        {
            Text = value,
            FontSize = 26,
            Foreground = TextDim,
            Margin = new Thickness(0, 0, 0, 10),
        });
    }

    private void AddUnsupportedNote()
    {
        DetailPanel.Children.Add(new Border
        {
            BorderBrush = Border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(2),
            Padding = new Thickness(8, 5, 8, 5),
            HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(0, 10, 0, 0),
            Child = new TextBlock
            {
                Text = LocalizationService.T("Detail.Unsupported"),
                FontSize = 10,
                Foreground = TextDim,
                TextWrapping = TextWrapping.Wrap,
            },
        });
    }

    private void AddReadOnlyNote()
    {
        DetailPanel.Children.Add(new Border
        {
            BorderBrush = Border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(2),
            Padding = new Thickness(8, 5, 8, 5),
            HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(0, 10, 0, 0),
            Child = new TextBlock
            {
                Text = LocalizationService.T("Detail.ReadOnly"),
                FontSize = 10,
                Foreground = TextDim,
                TextWrapping = TextWrapping.Wrap,
            },
        });
    }

    private TextBlock BuildNote(string text) => new()
    {
        Text = text,
        FontSize = 12,
        Foreground = TextMain,
        TextWrapping = TextWrapping.Wrap,
        LineHeight = 22,
        Margin = new Thickness(0, 0, 0, 10),
    };

    // ---------------------------------------------------------------- writes

    private void ScheduleWrite(byte code, int value)
    {
        _pendingCode = code;
        _pendingValue = value;
        _writeTimer.Stop();
        _writeTimer.Start();
    }

    private async Task<bool> WriteChoiceAsync(byte code, int value, string label)
    {
        if (!_ddc.IsConnected)
        {
            SetStatus(LocalizationService.T("Status.NotConnectedWrite"));
            return false;
        }

        try
        {
            bool ok = await Task.Run(() => _ddc.TrySet(code, value));
            if (!ok)
            {
                SetStatus(string.Format(LocalizationService.T("Status.ValueRejected"), OsdCatalog.Describe(code)));
                return false;
            }

            // The MAG reports a different value space for Color Temperature reads,
            // so use the actual value instead of the one that was written.
            VcpReading? actual = await Task.Run(() => _ddc.Read(code));
            if (actual is { } reading)
            {
                _values[code] = reading.Current;

                // When the OSD language (0xCC) changes, switch the app UI to match.
                if (code == 0xCC)
                {
                    LocalizationService.Set(LocalizationService.CodeToCulture((byte)reading.Current));
                    ApplyLocalization();
                }
            }

            UpdateHeaderValues();
            SetStatus(string.Format(LocalizationService.T("Status.ValueSet"), OsdCatalog.Describe(code), label));
            RefreshCurrentPage();
            return true;
        }
        catch (Exception exception)
        {
            SetStatus(string.Format(LocalizationService.T("Status.WriteFailed"), OsdCatalog.Describe(code), exception.Message));
            return false;
        }
    }

    private async void WriteTimer_Tick(object? sender, EventArgs eventArgs)
    {
        _writeTimer.Stop();
        await WriteAsync(_pendingCode, _pendingValue);
    }

    private async Task WriteAsync(byte code, int value)
    {
        if (!_ddc.IsConnected)
        {
            SetStatus(LocalizationService.T("Status.NotConnectedWrite"));
            return;
        }

        int maximum = _maximums.TryGetValue(code, out int reported) && reported > 0 ? reported : 100;
        value = Math.Clamp(value, 0, maximum);

        try
        {
            bool ok = await Task.Run(() => _ddc.TrySet(code, value));
            if (ok)
            {
                _values[code] = value;
                SetStatus(string.Format(LocalizationService.T("Status.ValueSet"), OsdCatalog.Describe(code), value));
                UpdateHeaderValues();
            }
            else
            {
                VcpReading? actual = await Task.Run(() => _ddc.Read(code));
                if (actual is { } reading)
                {
                    _values[code] = reading.Current;
                }

                SetStatus(string.Format(LocalizationService.T("Status.ValueRejected"), OsdCatalog.Describe(code)));
                RefreshCurrentPage();
            }
        }
        catch (Exception exception)
        {
            SetStatus(string.Format(LocalizationService.T("Status.WriteFailed"), OsdCatalog.Describe(code), exception.Message));
        }
    }

    // ---------------------------------------------------------------- profiles

    private void LoadProfiles()
    {
        ProfileLoadResult result = _profileStore.Load();
        _profiles.Clear();
        _profiles.AddRange(result.Profiles);

        if (result.Error is not null)
        {
            SetStatus(result.Error);
        }
    }

    private void BuildProfilesPage()
    {
        ItemsPanel.Children.Clear();
        DetailPanel.Children.Clear();

        ItemsPanel.Children.Add(new TextBlock
        {
            Text = LocalizationService.T("Profiles.Title"),
            FontSize = 18,
            Foreground = TextMain,
            Margin = new Thickness(4, 2, 0, 4),
        });

        ItemsPanel.Children.Add(new TextBlock
        {
            Text = LocalizationService.T("Profiles.Description"),
            FontSize = 10,
            Foreground = TextDim,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(4, 0, 0, 12),
        });

        var save = new Button
        {
            Style = (Style)FindResource("ActionButton"),
            Content = LocalizationService.T("Profiles.Save"),
            HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(4, 0, 0, 14),
        };
        save.Click += SaveProfile_Click;
        ItemsPanel.Children.Add(save);

        if (_profiles.Count == 0)
        {
            ItemsPanel.Children.Add(new TextBlock
            {
                Text = LocalizationService.T("Profiles.None"),
                FontSize = 12,
                Foreground = TextDim,
                Margin = new Thickness(4, 6, 0, 0),
            });
        }

        foreach (Profile profile in _profiles.OrderByDescending(item => item.SavedAt).ToList())
        {
            ItemsPanel.Children.Add(BuildProfileCard(profile));
        }

        DetailPanel.Children.Add(new TextBlock
        {
            Text = LocalizationService.T("Profiles.Title"),
            FontSize = 20,
            FontWeight = FontWeights.SemiBold,
            Foreground = TextMain,
            Margin = new Thickness(0, 0, 0, 14),
        });

        DetailPanel.Children.Add(new TextBlock
        {
            Text = LocalizationService.T("Profiles.Info"),
            FontSize = 11,
            Foreground = TextMuted,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 10),
        });

        DetailPanel.Children.Add(new TextBlock
        {
            Text = $"Profile file:\n{_profileStore.FilePath}",
            FontSize = 10,
            Foreground = TextDim,
            TextWrapping = TextWrapping.Wrap,
        });
    }

    private Border BuildProfileCard(Profile profile)
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var info = new StackPanel { Margin = new Thickness(4, 2, 12, 2) };
        info.Children.Add(new TextBlock
        {
            Text = profile.Name,
            FontSize = 13,
            Foreground = TextMain,
        });
        info.Children.Add(new TextBlock
        {
            Text = profile.SavedAt.ToString("g", CultureInfo.CurrentCulture),
            FontSize = 9,
            Foreground = TextDim,
        });
        grid.Children.Add(info);

        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center,
        };

        var apply = new Button
        {
            Style = (Style)FindResource("ActionButton"),
            Content = LocalizationService.T("Profiles.Apply"),
            FontSize = 10,
            Padding = new Thickness(8, 4, 8, 4),
            IsEnabled = _ddc.IsConnected,
        };
        apply.Click += async (_, _) => await ApplyProfileAsync(profile, apply);
        actions.Children.Add(apply);

        var delete = new Button
        {
            Style = (Style)FindResource("ActionButton"),
            Content = LocalizationService.T("Profiles.Delete"),
            FontSize = 10,
            Padding = new Thickness(8, 4, 8, 4),
        };
        delete.Click += (_, _) => DeleteProfile(profile);
        actions.Children.Add(delete);

        Grid.SetColumn(actions, 1);
        grid.Children.Add(actions);

        return new Border
        {
            Background = SurfaceAlt,
            BorderBrush = Border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(3),
            Padding = new Thickness(6, 4, 6, 4),
            Margin = new Thickness(4, 0, 4, 6),
            Child = grid,
        };
    }

    private void SaveProfile_Click(object sender, RoutedEventArgs eventArgs)
    {
        var dialog = new NameDialog("Save profile", $"Profile {_profiles.Count + 1}")
        {
            Owner = this,
        };

        if (dialog.ShowDialog() != true) return;

        var values = new Dictionary<string, int>();
        foreach (byte code in OsdCatalog.ProfileCodes)
        {
            if (_values.TryGetValue(code, out int value))
            {
                values[$"{code:X2}"] = value;
            }
        }

        if (values.Count == 0)
        {
            SetStatus(LocalizationService.T("Status.NoReadableSettings"));
            return;
        }

        Profile? existing = _profiles.FirstOrDefault(
            profile => profile.Name.Equals(dialog.Value, StringComparison.OrdinalIgnoreCase));

        if (existing is not null)
        {
            existing.Values = values;
            existing.SavedAt = DateTime.Now;
            existing.Preset = CurrentPreset();
        }
        else
        {
            _profiles.Add(new Profile
            {
                Name = dialog.Value,
                Values = values,
                SavedAt = DateTime.Now,
                Preset = CurrentPreset(),
            });
        }

        if (PersistProfiles())
        {
            SetStatus(string.Format(LocalizationService.T("Status.ProfileSaved"), dialog.Value));
        }

        BuildProfilesPage();
    }

    private async Task ApplyProfileAsync(Profile profile, Button button)
    {
        if (!_ddc.IsConnected)
        {
            SetStatus(LocalizationService.T("Status.ProfileNotApplied"));
            return;
        }

        button.IsEnabled = false;
        var failures = new List<string>();

        try
        {
            var entries = (profile.Values ?? new Dictionary<string, int>()).ToArray();
            foreach ((string key, int storedValue) in entries
                .OrderBy(pair => byte.TryParse(pair.Key, NumberStyles.HexNumber,
                    CultureInfo.InvariantCulture, out byte rankCode)
                        ? OsdCatalog.ProfileApplyRank(rankCode)
                        : 9))
            {
                if (!byte.TryParse(key, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte code))
                {
                    continue;
                }

                // A profile must never switch the input and black out the display.
                if (code == OsdCatalog.InputSourceCode) continue;

                // Read-only codes (FreeSync) are stored for reference but never written back.
                if (!OsdCatalog.IsProfileWritable(code)) continue;

                // Color Temperature uses 4–7 on read but 8/5/4/11 on write.
                int value = OsdCatalog.ProfileWriteValue(code, storedValue);
                if (_maximums.TryGetValue(code, out int maximum) && maximum > 0)
                {
                    value = Math.Clamp(value, 0, maximum);
                }

                bool ok = await Task.Run(() => _ddc.TrySet(code, value));

                // Always use the value the monitor reports, not the one that was written.
                VcpReading? actual = await Task.Run(() => _ddc.Read(code));
                if (actual is { } reading)
                {
                    _values[code] = reading.Current;
                }

                if (!ok)
                {
                    failures.Add(OsdCatalog.Describe(code));
                }
            }

            // The profile wrote the preset's Brightness/Contrast, so name that preset again.
            if (profile.Preset is { } preset)
            {
                RememberPreset(preset);
            }

            UpdateHeaderValues();
            SetStatus(failures.Count == 0
                ? string.Format(LocalizationService.T("Status.ProfileApplied"), profile.Name)
                : string.Format(LocalizationService.T("Status.ProfileAppliedWithRejections"), profile.Name, string.Join(", ", failures)));
        }
        catch (Exception exception)
        {
            SetStatus(string.Format(LocalizationService.T("Status.ProfileFailed"), profile.Name, exception.Message));
        }
        finally
        {
            RefreshCurrentPage();
        }
    }

    private void DeleteProfile(Profile profile)
    {
        MessageBoxResult answer = MessageBox.Show(
            this,
            $"Delete profile \"{profile.Name}\"?",
            "MSI MAG Control",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (answer != MessageBoxResult.Yes) return;

        _profiles.Remove(profile);
        if (PersistProfiles())
        {
            SetStatus($"Profile \"{profile.Name}\" deleted");
        }

        BuildProfilesPage();
    }

    private bool PersistProfiles()
    {
        if (_profileStore.TrySave(_profiles, out string? error))
        {
            return true;
        }

        SetStatus(error ?? LocalizationService.T("Status.CouldNotSave"));
        return false;
    }

    // ---------------------------------------------------------------- shell events

    private void SetStatus(string text) => StatusText.Text = text;

    private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs eventArgs)
    {
        if (eventArgs.ChangedButton != MouseButton.Left) return;

        try
        {
            DragMove();
        }
        catch (InvalidOperationException)
        {
            // The mouse button was released before the drag started.
        }
    }

    private void Minimize_Click(object sender, RoutedEventArgs eventArgs) => HideToTray();

    private void Close_Click(object sender, RoutedEventArgs eventArgs) => HideToTray();

    private void HideToTray()
    {
        Hide();
        _tray?.ShowBalloonTip(1200, "MSI MAG Control", "Still running in the notification area.", Forms.ToolTipIcon.Info);
    }

    private void MonitorButton_Click(object sender, RoutedEventArgs eventArgs)
    {
        var menu = new ContextMenu();

        for (int index = 0; index < _ddc.Monitors.Count; index++)
        {
            int monitorIndex = index;
            var item = new MenuItem
            {
                Header = $"{index + 1}. {_ddc.Monitors[index].Description}",
                IsCheckable = true,
                IsChecked = index == _ddc.SelectedIndex,
            };
            item.Click += async (_, _) =>
            {
                _ddc.Select(monitorIndex);
                UpdateConnectionUi();
                await ReadAllAsync();
                SetStatus($"Using {_ddc.SelectedName}");
            };
            menu.Items.Add(item);
        }

        if (menu.Items.Count == 0)
        {
            menu.Items.Add(new MenuItem { Header = "No DDC/CI monitors", IsEnabled = false });
        }

        menu.PlacementTarget = MonitorButton;
        menu.IsOpen = true;
    }

    private async void Reconnect_Click(object sender, RoutedEventArgs eventArgs)
    {
        ReconnectButton.IsEnabled = false;
        try
        {
            await ConnectAndReadAsync();
        }
        catch (Exception exception)
        {
            SetStatus($"Reconnect failed: {exception.Message}");
        }
        finally
        {
            ReconnectButton.IsEnabled = true;
        }
    }

    private void SetupTray()
    {
        System.Drawing.Icon icon = System.Drawing.SystemIcons.Application;
        try
        {
            if (Environment.ProcessPath is { Length: > 0 } exe)
            {
                icon = System.Drawing.Icon.ExtractAssociatedIcon(exe) ?? icon;
            }
        }
        catch (ArgumentException)
        {
            // Fall back to the stock icon if the executable has no icon resource.
        }

        _tray = new Forms.NotifyIcon
        {
            Text = "MSI MAG Control",
            Icon = icon,
            Visible = true,
        };

        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Open MSI MAG Control", null, (_, _) => Dispatcher.Invoke(ShowFromTray));
        menu.Items.Add("Exit", null, (_, _) => Dispatcher.Invoke(ExitApplication));
        _tray.ContextMenuStrip = menu;
        _tray.DoubleClick += (_, _) => Dispatcher.Invoke(ShowFromTray);
    }

    private void ShowFromTray()
    {
        Show();
        WindowState = WindowState.Normal;
        Activate();
    }

    private void ExitApplication()
    {
        _exitRequested = true;
        _allowClose = true;
        if (_tray is not null)
        {
            _tray.Visible = false;
            _tray.Dispose();
            _tray = null;
        }

        Application.Current.Shutdown();
    }

    private void MainWindow_Closing(object? sender, CancelEventArgs eventArgs)
    {
        if (_exitRequested || _allowClose)
        {
            _ddc.Dispose();
            _tray?.Dispose();
            _tray = null;
            return;
        }

        eventArgs.Cancel = true;
        HideToTray();
    }
}
