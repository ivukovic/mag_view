using System.Threading;
using MsiMagControl.Interop;
using MsiMagControl.Models;

namespace MsiMagControl.Services;

/// <summary>
/// Thin, synchronous wrapper around the Windows Dxva2 DDC/CI API.
/// Every call is expected to be invoked from a background thread because a
/// monitor round-trip blocks for tens of milliseconds.
/// </summary>
public sealed class DdcService : IDisposable
{
    private const int ReadAttempts = 3;
    private const int RetryDelayMilliseconds = 20;

    private readonly List<NativeMethods.PhysicalMonitor[]> _blocks = new();
    private readonly List<MonitorInfo> _monitors = new();

    public sealed record MonitorInfo(IntPtr Handle, string Description);

    public IReadOnlyList<MonitorInfo> Monitors => _monitors;

    public int SelectedIndex { get; private set; }

    public bool IsConnected => _monitors.Count > 0;

    public string SelectedName =>
        SelectedIndex >= 0 && SelectedIndex < _monitors.Count
            ? _monitors[SelectedIndex].Description
            : "No DDC/CI monitor";

    /// <summary>Enumerates every physical monitor reachable through the display API.</summary>
    public bool Connect()
    {
        Dispose();

        NativeMethods.MonitorEnumProc callback = EnumerateMonitor;
        NativeMethods.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, callback, IntPtr.Zero);
        GC.KeepAlive(callback);

        int preferred = _monitors.FindIndex(
            monitor => monitor.Description.Contains("MSI", StringComparison.OrdinalIgnoreCase));
        SelectedIndex = preferred >= 0 ? preferred : 0;
        return IsConnected;
    }

    public void Select(int index)
    {
        if (index >= 0 && index < _monitors.Count)
        {
            SelectedIndex = index;
        }
    }

    /// <summary>Reads a VCP code, retrying a few times to hide transient DDC failures.</summary>
    public VcpReading? Read(byte code)
    {
        if (!IsConnected) return null;

        IntPtr handle = _monitors[SelectedIndex].Handle;
        for (int attempt = 0; attempt < ReadAttempts; attempt++)
        {
            if (NativeMethods.GetVCPFeatureAndVCPFeatureReply(
                    handle, code, out _, out uint current, out uint maximum))
            {
                return new VcpReading((int)current, (int)maximum);
            }

            if (attempt < ReadAttempts - 1)
            {
                Thread.Sleep(RetryDelayMilliseconds);
            }
        }

        return null;
    }

    public bool TrySet(byte code, int value)
    {
        if (!IsConnected) return false;

        int clamped = Math.Clamp(value, 0, ushort.MaxValue);
        return NativeMethods.SetVCPFeature(_monitors[SelectedIndex].Handle, code, (uint)clamped);
    }

    public void Dispose()
    {
        foreach (NativeMethods.PhysicalMonitor[] block in _blocks)
        {
            NativeMethods.DestroyPhysicalMonitors((uint)block.Length, block);
        }

        _blocks.Clear();
        _monitors.Clear();
        SelectedIndex = 0;
    }

    private bool EnumerateMonitor(IntPtr monitor, IntPtr deviceContext, ref NativeMethods.Rect rect, IntPtr data)
    {
        if (!NativeMethods.GetNumberOfPhysicalMonitorsFromHMONITOR(monitor, out uint count) || count == 0)
        {
            return true;
        }

        var physicalMonitors = new NativeMethods.PhysicalMonitor[count];
        if (!NativeMethods.GetPhysicalMonitorsFromHMONITOR(monitor, count, physicalMonitors))
        {
            return true;
        }

        _blocks.Add(physicalMonitors);
        foreach (NativeMethods.PhysicalMonitor physical in physicalMonitors)
        {
            string name = string.IsNullOrWhiteSpace(physical.Description)
                ? "Generic PnP monitor"
                : physical.Description!;
            _monitors.Add(new MonitorInfo(physical.Handle, name));
        }

        return true;
    }
}
