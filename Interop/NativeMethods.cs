using System.Runtime.InteropServices;

namespace MsiMagControl.Interop;

/// <summary>Win32 DDC/CI entry points from <c>dxva2.dll</c> and <c>user32.dll</c>.</summary>
internal static class NativeMethods
{
    internal const int MonitorDescriptionLength = 128;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    internal struct PhysicalMonitor
    {
        internal IntPtr Handle;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = MonitorDescriptionLength)]
        internal string? Description;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct Rect
    {
        internal int Left;
        internal int Top;
        internal int Right;
        internal int Bottom;
    }

    internal delegate bool MonitorEnumProc(IntPtr monitor, IntPtr deviceContext, ref Rect rect, IntPtr data);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool EnumDisplayMonitors(IntPtr deviceContext, IntPtr clipRect, MonitorEnumProc callback, IntPtr data);

    [DllImport("dxva2.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr monitor, out uint count);

    [DllImport("dxva2.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr monitor, uint count, [Out] PhysicalMonitor[] monitors);

    [DllImport("dxva2.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool GetVCPFeatureAndVCPFeatureReply(IntPtr monitor, byte code, out uint type, out uint currentValue, out uint maximumValue);

    [DllImport("dxva2.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool SetVCPFeature(IntPtr monitor, byte code, uint value);

    [DllImport("dxva2.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool DestroyPhysicalMonitors(uint count, [In] PhysicalMonitor[] monitors);

    internal const int HorzRes = 8;
    internal const int VertRes = 10;
    internal const int VRefresh = 116;

    [DllImport("user32.dll")]
    internal static extern IntPtr GetDC(IntPtr window);

    [DllImport("user32.dll")]
    internal static extern int ReleaseDC(IntPtr window, IntPtr deviceContext);

    [DllImport("gdi32.dll")]
    internal static extern int GetDeviceCaps(IntPtr deviceContext, int index);

    // ---- Display configuration (HDR / advanced color state)

    internal const uint QdcOnlyActivePaths = 0x2;
    internal const uint ModeInfoTypeSource = 1;
    internal const int DeviceInfoGetAdvancedColorInfo = 9;

    /// <summary>DISPLAYCONFIG_PATH_INFO; only the fields this app reads are named.</summary>
    [StructLayout(LayoutKind.Explicit, Size = 72)]
    internal struct DisplayConfigPathInfo
    {
        [FieldOffset(12)] internal uint SourceModeInfoIdx;
        [FieldOffset(20)] internal uint TargetAdapterIdLow;
        [FieldOffset(24)] internal int TargetAdapterIdHigh;
        [FieldOffset(28)] internal uint TargetId;
    }

    /// <summary>DISPLAYCONFIG_MODE_INFO; the source-mode fields of the union are named.</summary>
    [StructLayout(LayoutKind.Explicit, Size = 64)]
    internal struct DisplayConfigModeInfo
    {
        [FieldOffset(0)] internal uint InfoType;
        [FieldOffset(28)] internal int SourcePositionX;
        [FieldOffset(32)] internal int SourcePositionY;
    }

    /// <summary>DISPLAYCONFIG_GET_ADVANCED_COLOR_INFO.</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct DisplayConfigAdvancedColorInfo
    {
        internal int Type;
        internal uint Size;
        internal uint AdapterIdLow;
        internal int AdapterIdHigh;
        internal uint Id;
        internal uint Value;
        internal int ColorEncoding;
        internal int BitsPerColorChannel;
    }

    [DllImport("user32.dll")]
    internal static extern int GetDisplayConfigBufferSizes(uint flags, out uint pathCount, out uint modeCount);

    [DllImport("user32.dll")]
    internal static extern int QueryDisplayConfig(uint flags, ref uint pathCount, [Out] DisplayConfigPathInfo[] paths,
        ref uint modeCount, [Out] DisplayConfigModeInfo[] modes, IntPtr currentTopologyId);

    [DllImport("user32.dll")]
    internal static extern int DisplayConfigGetDeviceInfo(ref DisplayConfigAdvancedColorInfo request);

    internal const int DwmwaUseImmersiveDarkModeBefore20H1 = 19;
    internal const int DwmwaUseImmersiveDarkMode = 20;
    internal const int DwmwaCaptionColor = 35;
    internal const int DwmwaTextColor = 36;
    internal const int DwmwaBorderColor = 34;

    [DllImport("dwmapi.dll")]
    internal static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
}
