namespace Froststrap.Utility;

/// <summary>
/// Starts a join through Spectre so Windows opens the installed player.
/// A raw roblox:// link is handed to whichever app owns that protocol, which is often the Microsoft Store build.
/// </summary>
public static class RobloxLaunch
{
    public static void Start(string uri)
    {
        var app = Paths.Application;
        if (!string.IsNullOrWhiteSpace(app) && File.Exists(app))
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = app,
                ArgumentList = { uri },
                UseShellExecute = false,
                WorkingDirectory = Path.GetDirectoryName(app) ?? ""
            });
            return;
        }

        Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true });
    }
}
