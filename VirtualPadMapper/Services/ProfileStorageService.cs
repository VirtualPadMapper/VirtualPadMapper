using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using VirtualPadMapper.Models;

namespace VirtualPadMapper.Services;

/// <summary>
/// Persists remapping profiles as JSON files under %AppData%\VirtualPadMapper\profiles.
/// </summary>
public sealed class ProfileStorageService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public string ProfilesDirectory { get; }

    public ProfileStorageService(string? profilesDirectory = null)
    {
        ProfilesDirectory = profilesDirectory ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "VirtualPadMapper",
            "profiles");
    }

    public List<RemapProfile> LoadAllProfiles()
    {
        Directory.CreateDirectory(ProfilesDirectory);
        var profiles = new List<RemapProfile>();

        foreach (string file in Directory.EnumerateFiles(ProfilesDirectory, "*.json"))
        {
            try
            {
                string json = File.ReadAllText(file);
                var profile = JsonSerializer.Deserialize<RemapProfile>(json, JsonOptions);
                if (profile is not null)
                    profiles.Add(profile);
            }
            catch
            {
                // Ignore corrupted user JSON files rather than crashing startup.
            }
        }

        if (profiles.Count == 0)
        {
            var defaultProfile = RemapProfile.CreateDefaultFpsProfile();
            SaveProfile(defaultProfile);
            profiles.Add(defaultProfile);
        }

        return profiles.OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public void SaveProfile(RemapProfile profile)
    {
        Directory.CreateDirectory(ProfilesDirectory);
        string filePath = GetProfileFilePath(profile.Name);
        string json = JsonSerializer.Serialize(profile, JsonOptions);
        File.WriteAllText(filePath, json);
    }

    public void DeleteProfile(string profileName)
    {
        string filePath = GetProfileFilePath(profileName);
        if (File.Exists(filePath))
            File.Delete(filePath);
    }

    public void ExportProfile(RemapProfile profile, string destinationFilePath)
    {
        string json = JsonSerializer.Serialize(profile, JsonOptions);
        File.WriteAllText(destinationFilePath, json);
    }

    public RemapProfile ImportProfile(string sourceFilePath)
    {
        string json = File.ReadAllText(sourceFilePath);
        return JsonSerializer.Deserialize<RemapProfile>(json, JsonOptions)
               ?? throw new InvalidDataException("The selected file is not a valid VirtualPadMapper profile.");
    }

    public static string SerializeProfile(RemapProfile profile) =>
        JsonSerializer.Serialize(profile, JsonOptions);

    public static RemapProfile? DeserializeProfile(string json) =>
        JsonSerializer.Deserialize<RemapProfile>(json, JsonOptions);

    private string GetProfileFilePath(string profileName)
    {
        string safeName = string.Concat(profileName.Select(c =>
            Path.GetInvalidFileNameChars().Contains(c) ? '_' : c)).Trim();
        if (string.IsNullOrEmpty(safeName))
            safeName = "Profile";
        return Path.Combine(ProfilesDirectory, $"{safeName}.json");
    }
}
