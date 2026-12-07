using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using MsiMagControl.Services;
using Brush = System.Windows.Media.Brush;
using Brushes = System.Windows.Media.Brushes;

namespace MsiMagControl;

/// <summary>Small modal prompt used when a profile needs a name.</summary>
public sealed class NameDialog : Window
{
    private readonly TextBox _nameBox;

    public NameDialog(string title, string initialValue)
    {
        Title = title;
        Width = 400;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false;
        Background = ThemeBrush("ThemeBackground", Brushes.White);

        Content = new Border
        {
            Background = ThemeBrush("ThemeBackground", Brushes.White),
            Padding = new Thickness(20, 16, 20, 16),
            Child = BuildContent(title, initialValue, out _nameBox),
        };

        SourceInitialized += (_, _) => AppTheme.TintTitleBar(this);

        Loaded += (_, _) =>
        {
            _nameBox.Focus();
            _nameBox.SelectAll();
        };
    }

    public string Value => _nameBox.Text.Trim();

    private static Brush ThemeBrush(string key, Brush fallback) =>
        Application.Current?.TryFindResource(key) as Brush ?? fallback;

    private UIElement BuildContent(string title, string initialValue, out TextBox nameBox)
    {
        var panel = new StackPanel();

        panel.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 20,
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 0, 0, 14),
        });

        panel.Children.Add(new TextBlock
        {
            Text = "Profile name",
            FontSize = 12,
            Foreground = ThemeBrush("ThemeTextSecondary", Brushes.Gray),
            Margin = new Thickness(0, 0, 0, 6),
        });

        nameBox = new TextBox
        {
            Text = initialValue,
            Style = (Style)Application.Current.FindResource("AppTextBox"),
        };
        nameBox.KeyDown += (_, eventArgs) =>
        {
            if (eventArgs.Key == System.Windows.Input.Key.Enter && Value.Length > 0)
            {
                DialogResult = true;
            }
        };
        panel.Children.Add(nameBox);

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 18, 0, 0),
        };

        var cancel = new Button
        {
            Content = "Cancel",
            Style = (Style)Application.Current.FindResource("ActionButton"),
            MinWidth = 88,
            IsCancel = true,
        };

        var save = new Button
        {
            Content = "Save",
            Style = (Style)Application.Current.FindResource("PrimaryButton"),
            MinWidth = 88,
            Margin = new Thickness(8, 0, 0, 0),
            IsDefault = true,
        };
        save.Click += (_, _) =>
        {
            if (Value.Length > 0)
            {
                DialogResult = true;
            }
        };

        buttons.Children.Add(cancel);
        buttons.Children.Add(save);
        panel.Children.Add(buttons);

        return panel;
    }
}
