using System.IO;
using System.Text.Json;
using MsiMagControl.Models;

namespace MsiMagControl.Services;

/// <summary>Persists named profiles as a JSON array in the user's roaming profile.</summary>
public sealed class ProfileStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
    };

    public ProfileStore()
        : this(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "MSI MAG Control",
            "profiles.json"))
    {
    }

    public ProfileStore(string filePath)
    {
        FilePath = filePath;
        PresetFilePath = Path.Combine(Path.GetDirectoryName(filePath) ?? string.Empty, "last-preset.json");
    }

    public string FilePath { get; }

    /// <summary>Remembers the preset last applied from the app across restarts.</summary>
    public string PresetFilePath { get; }

    public PresetSelection? LoadLastPreset()
    {
        try
        {
            return File.Exists(PresetFilePath)
                ? JsonSerializer.Deserialize<PresetSelection>(File.ReadAllText(PresetFilePath), JsonOptions)
                : null;
        }
        catch (Exception exception) when (exception is IOException or JsonException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>Best effort: losing the remembered preset only hides the header label.</summary>
    public void SaveLastPreset(PresetSelection preset)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(PresetFilePath) ?? string.Empty);
            File.WriteAllText(PresetFilePath, JsonSerializer.Serialize(preset, JsonOptions));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }

    public ProfileLoadResult Load()
    {
        if (!File.Exists(FilePath))
        {
            return new ProfileLoadResult(Array.Empty<Profile>(), null);
        }

        try
        {
            string json = File.ReadAllText(FilePath);
            List<Profile>? profiles = JsonSerializer.Deserialize<List<Profile>>(json, JsonOptions);
            return new ProfileLoadResult(profiles ?? new List<Profile>(), null);
        }
        catch (Exception exception) when (exception is IOException or JsonException or UnauthorizedAccessException)
        {
            return new ProfileLoadResult(Array.Empty<Profile>(), $"Could not load profiles: {exception.Message}");
        }
    }

    /// <summary>Writes through a temporary file so an interrupted save cannot corrupt the list.</summary>
    public bool TrySave(IReadOnlyCollection<Profile> profiles, out string? error)
    {
        string? directory = Path.GetDirectoryName(FilePath);
        string temporaryPath = FilePath + ".tmp";

        try
        {
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllText(temporaryPath, JsonSerializer.Serialize(profiles, JsonOptions));
            File.Move(temporaryPath, FilePath, overwrite: true);
            error = null;
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            error = $"Could not save profiles: {exception.Message}";

            try
            {
                if (File.Exists(temporaryPath)) File.Delete(temporaryPath);
            }
            catch (IOException)
            {
                // Best effort cleanup only.
            }

            return false;
        }
    }
}
