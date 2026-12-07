using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using MsiMagControl.Services;

namespace MsiMagControl;

public partial class App : Application
{
    private static Mutex? _instanceMutex;

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool IsIconic(IntPtr hWnd);

    private const int SW_RESTORE = 9;

    protected override void OnStartup(StartupEventArgs eventArgs)
    {
        // Single instance: if another instance is already running, bring it to front and exit.
        _instanceMutex = new Mutex(true, "MSI_MAG_Control_SingleInstance", out bool createdNew);
        if (!createdNew)
        {
            BringExistingInstanceToFront();
            _instanceMutex.Close();
            _instanceMutex = null;
            Shutdown();
            return;
        }

        // Follow the current Windows light/dark theme and accent colour.
        AppTheme.Apply(Resources);

        base.OnStartup(eventArgs);

        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;
    }

    private static void BringExistingInstanceToFront()
    {
        var current = Process.GetCurrentProcess();
        foreach (var process in Process.GetProcessesByName(current.ProcessName))
        {
            if (process.Id == current.Id || process.HasExited)
                continue;

            IntPtr hWnd = process.MainWindowHandle;
            if (hWnd != IntPtr.Zero)
            {
                if (IsIconic(hWnd))
                    ShowWindow(hWnd, SW_RESTORE);
                SetForegroundWindow(hWnd);
            }
            break;
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _instanceMutex?.Close();
        _instanceMutex = null;
        base.OnExit(e);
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
