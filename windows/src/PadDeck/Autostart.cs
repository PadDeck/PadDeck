using System.IO;
using Microsoft.Win32;

namespace PadDeck;

/// <summary>"Start with Windows" for this user only; needs no administrator rights.</summary>
static class Autostart
{
    const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run", Approved = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run", Name = "PadDeck";
    static string Command => $"\"{Environment.ProcessPath}\" --background";

    public static bool Enabled
    {
        get
        {
            using var r = Registry.CurrentUser.OpenSubKey(Run);
            if (r?.GetValue(Name) is not string) return false;
            // Task Manager's switch: an odd first byte means the user turned it off there.
            using var a = Registry.CurrentUser.OpenSubKey(Approved);
            return a?.GetValue(Name) is not byte[] { Length: > 0 } b || (b[0] & 1) == 0;
        }
        set
        {
            using var r = Registry.CurrentUser.CreateSubKey(Run);
            if (value)
            {
                r.SetValue(Name, Command);
                using var a = Registry.CurrentUser.OpenSubKey(Approved, true);
                a?.DeleteValue(Name, false);
            }
            else r.DeleteValue(Name, false);
        }
    }

    /// <summary>Only the installed copy, not one run from Downloads or a USB stick.</summary>
    public static bool Installed(string? path = null)
    {
        var dir = Path.GetDirectoryName(path ?? Environment.ProcessPath);
        return dir != null && System.IO.File.Exists(Path.Combine(dir, "unins000.exe"));
    }
    /// <summary>After an update or a move the entry must point at this copy.</summary>
    public static void Repair()
    {
        using var r = Registry.CurrentUser.OpenSubKey(Run, true);
        if (Installed() && r?.GetValue(Name) is string s && s != Command) r.SetValue(Name, Command);
    }
}
