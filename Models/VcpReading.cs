namespace MsiMagControl.Models;

/// <summary>Current and maximum value reported by a monitor for a VCP code.</summary>
public readonly record struct VcpReading(int Current, int Maximum);
