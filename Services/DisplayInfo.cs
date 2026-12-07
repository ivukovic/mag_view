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
}
