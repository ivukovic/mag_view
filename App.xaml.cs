using System.IO;
using System.Windows;
using System.Windows.Threading;
using MsiMagControl.Services;

namespace MsiMagControl;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs eventArgs)
    {
        // Follow the current Windows light/dark theme and accent colour.
        AppTheme.Apply(Resources);

        base.OnStartup(eventArgs);

        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;
    }

    private static string LogPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "MSI MAG Control",
        "crash.log");

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs eventArgs)
    {
        Log(eventArgs.Exception);
        MessageBox.Show(
            $"MSI MAG Control hit an unexpected error:\n\n{eventArgs.Exception.Message}\n\nDetails were written to:\n{LogPath}",
            "MSI MAG Control",
            MessageBoxButton.OK,
            MessageBoxImage.Error);
        eventArgs.Handled = true;
    }

    private static void OnDomainUnhandledException(object sender, UnhandledExceptionEventArgs eventArgs)
    {
        if (eventArgs.ExceptionObject is Exception exception)
        {
            Log(exception);
        }
    }

    private static void Log(Exception exception)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(LogPath)!);
            File.AppendAllText(
                LogPath,
                $"[{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss}] {exception}{Environment.NewLine}{Environment.NewLine}");
        }
        catch
        {
            // Never let logging take the app down.
        }
    }
}
