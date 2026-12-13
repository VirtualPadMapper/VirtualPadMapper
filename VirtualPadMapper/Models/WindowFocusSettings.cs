namespace VirtualPadMapper.Models;

/// <summary>
/// Configures automatic pause/resume when the user Alt+Tabs away from target game or Remote Play windows.
/// </summary>
public sealed class WindowFocusSettings
{
    public bool AutoPauseWhenUnfocused { get; set; } = false;
    public string TargetProcessNames { get; set; } = "XboxPcApp, XboxApp, RemotePlay, Chiaki, chiaki-ng";

    public static bool MatchesProcess(string? processName, string targetList)
    {
        if (string.IsNullOrWhiteSpace(processName) || string.IsNullOrWhiteSpace(targetList))
            return false;

        string normalized = processName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
            ? processName[..^4]
            : processName;

        string[] targets = targetList.Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (string raw in targets)
        {
            string entry = raw.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? raw[..^4] : raw;
            if (string.Equals(normalized, entry, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }
}
