using System.Runtime.InteropServices;
using MsiMagControl.Interop;

namespace MsiMagControl.Services;

/// <summary>Reads the active display mode for the OSD header.</summary>
public static class DisplayInfo
{
    public readonly record struct DisplayMode(int Width, int Height, int RefreshHz);

    public static DisplayMode? TryGetPrimaryMode()
    {
        IntPtr deviceContext = NativeMethods.GetDC(IntPtr.Zero);
        if (deviceContext == IntPtr.Zero) return null;

        try
        {
            int width = NativeMethods.GetDeviceCaps(deviceContext, NativeMethods.HorzRes);
            int height = NativeMethods.GetDeviceCaps(deviceContext, NativeMethods.VertRes);
            int refresh = NativeMethods.GetDeviceCaps(deviceContext, NativeMethods.VRefresh);
            return width > 0 && height > 0
                ? new DisplayMode(width, height, refresh)
                : null;
        }
        finally
        {
            NativeMethods.ReleaseDC(IntPtr.Zero, deviceContext);
        }
    }

    /// <summary>
    /// Whether Windows HDR is on for the primary display, or null when it cannot be read.
    /// The monitor does not expose HDR over DDC/CI; it follows the HDR signal Windows sends.
    /// </summary>
    public static bool? TryGetPrimaryHdr()
    {
        if (NativeMethods.GetDisplayConfigBufferSizes(NativeMethods.QdcOnlyActivePaths, out uint pathCount, out uint modeCount) != 0)
        {
            return null;
        }

        var paths = new NativeMethods.DisplayConfigPathInfo[pathCount];
        var modes = new NativeMethods.DisplayConfigModeInfo[modeCount];
        if (NativeMethods.QueryDisplayConfig(NativeMethods.QdcOnlyActivePaths, ref pathCount, paths, ref modeCount, modes, IntPtr.Zero) != 0)
        {
            return null;
        }

        for (int i = 0; i < pathCount; i++)
        {
            uint modeIndex = paths[i].SourceModeInfoIdx;
            if (modeIndex >= modeCount) continue;

            NativeMethods.DisplayConfigModeInfo source = modes[modeIndex];
            bool primary = source.InfoType == NativeMethods.ModeInfoTypeSource
                && source.SourcePositionX == 0
                && source.SourcePositionY == 0;
            if (!primary) continue;

            var request = new NativeMethods.DisplayConfigAdvancedColorInfo
            {
                Type = NativeMethods.DeviceInfoGetAdvancedColorInfo,
                Size = (uint)Marshal.SizeOf<NativeMethods.DisplayConfigAdvancedColorInfo>(),
                AdapterIdLow = paths[i].TargetAdapterIdLow,
                AdapterIdHigh = paths[i].TargetAdapterIdHigh,
                Id = paths[i].TargetId,
            };
            if (NativeMethods.DisplayConfigGetDeviceInfo(ref request) != 0) return null;

            // Bit 1: advanced color enabled. Bit 2: wide color enforced, which is SDR with
            // automatic color management, not HDR.
            bool enabled = (request.Value & 0x2) != 0;
            bool wideColorOnly = (request.Value & 0x4) != 0;
            return enabled && !wideColorOnly;
        }

        return null;
    }
}
