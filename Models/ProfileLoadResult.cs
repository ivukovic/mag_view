namespace MsiMagControl.Models;

/// <summary>Result of loading the profile file; <see cref="Error"/> is set when loading failed.</summary>
public sealed record ProfileLoadResult(IReadOnlyList<Profile> Profiles, string? Error);
