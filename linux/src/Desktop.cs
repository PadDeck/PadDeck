using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using PadDraw;
using SkiaSharp;
using static PadDraw.L;

namespace PadDeck;

static class Shell
{
    /// <summary>Runs a small system program without a shell. Null when it is missing, fails or hangs.</summary>
    public static string? Ask(string program, params string[] args)
    {
        try
        {
            var i = new ProcessStartInfo(program) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
            foreach (var a in args) i.ArgumentList.Add(a);
            i.Environment["LC_ALL"] = "C";
            using var p = Process.Start(i)!;
            p.ErrorDataReceived += (_, _) => { }; p.BeginErrorReadLine();
            using var output = p.StandardOutput; // once asked for, Process no longer closes it itself
            var o = output.ReadToEndAsync();
            if (!p.WaitForExit(3000)) { p.Kill(); return null; }
            return p.ExitCode == 0 ? o.Result : null;
        }
        catch (Exception e) when (e is Win32Exception or InvalidOperationException) { return null; }
    }
    /// <summary>
    /// Starts something that outlives us. The shell is only there to send its output nowhere: with a pipe of ours it would
    /// be hit by a broken one when PadDeck closes. The program and its arguments are passed apart, never as shell text.
    /// </summary>
    public static bool Start(string program, params string[] args)
    {
        if (!program.Contains('/') && Which(program) is null) return false;
        try
        {
            var i = new ProcessStartInfo("/bin/sh") { UseShellExecute = false };
            foreach (var a in (string[])["-c", "exec setsid --fork \"$@\" </dev/null >/dev/null 2>&1", "sh", program, .. args]) i.ArgumentList.Add(a);
            using var p = Process.Start(i)!;
            return p.WaitForExit(3000) && p.ExitCode == 0;
        }
        catch (Exception e) when (e is Win32Exception or InvalidOperationException) { return false; }
    }
    static string? Which(string program) => (Environment.GetEnvironmentVariable("PATH") ?? "/usr/bin:/bin").Split(':').Select(d => System.IO.Path.Combine(d, program)).FirstOrDefault(File.Exists);
}

/// <summary>The default output of PipeWire or PulseAudio; both understand pactl. Slow calls (a few ms): background only.</summary>
static partial class Volume
{
    const string Sink = "@DEFAULT_SINK@";
    [GeneratedRegex(@"(\d+)%")] private static partial Regex Percent();

    public static double? Get() => Shell.Ask("pactl", "get-sink-volume", Sink) is { } s && Percent().Match(s) is { Success: true } m ? Math.Min(1, int.Parse(m.Groups[1].Value) / 100.0) : null;
    public static bool? Muted => Shell.Ask("pactl", "get-sink-mute", Sink)?.Contains("yes");
    /// <summary>What the user hears: 0 while muted.</summary>
    public static double? Heard() => Get() is { } v ? Muted == true ? 0 : v : null;
    /// <summary>Turning the volume up also takes the mute off.</summary>
    public static bool Set(double v)
    {
        if (v > 0 && Muted == true) Shell.Ask("pactl", "set-sink-mute", Sink, "0");
        return Shell.Ask("pactl", "set-sink-volume", Sink, (v * 100).ToString("0", CultureInfo.InvariantCulture) + "%") != null;
    }
    public static bool? ToggleMute() => Shell.Ask("pactl", "set-sink-mute", Sink, "toggle") != null ? Muted : null;
}

static class Brightness
{
    static readonly string[] Order = ["firmware", "platform", "raw"];
    /// <summary>The same choice as in the service, which does the writing.</summary>
    public static double? Get(string dir = "/sys/class/backlight")
    {
        try
        {
            var best = Directory.EnumerateDirectories(dir).Select(d => (d, r: Array.IndexOf(Order, File.ReadAllText(Path.Combine(d, "type")).Trim()))).Where(x => x.r >= 0).OrderBy(x => x.r).FirstOrDefault().d;
            if (best is null) return null;
            double max = double.Parse(File.ReadAllText(Path.Combine(best, "max_brightness")), CultureInfo.InvariantCulture);
            return max > 0 ? Math.Clamp(double.Parse(File.ReadAllText(Path.Combine(best, "brightness")), CultureInfo.InvariantCulture) / max, 0, 1) : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or FormatException) { return null; }
    }
}

/// <summary>Writes the volume in the background, always only the newest value, so it never lags behind the finger.</summary>
sealed class LevelWriter
{
    readonly Lock gate = new();
    double? next;
    bool running;
    public void Write(double v)
    {
        lock (gate) { next = v; if (running) return; running = true; }
        ThreadPool.QueueUserWorkItem(_ =>
        {
            while (true)
            {
                double x;
                lock (gate) { if (next is null) { running = false; return; } x = next.Value; next = null; }
                Volume.Set(x);
            }
        });
    }
    public bool Busy { get { lock (gate) return running; } }
}

static class Actions
{
    /// <summary>GNOME has no clipboard history and no emoji panel that a key could open.</summary>
    public static readonly ActionKind[] Offered = [.. Enum.GetValues<ActionKind>().Where(k => k is not (ActionKind.Clipboard or ActionKind.Emoji))];
    public static bool HidesPanel(ActionKind k) => k is ActionKind.Snip or ActionKind.Screenshot;

    /// <summary>Returns the error text, or null on success. May take a moment: background only.</summary>
    public static string? Run(PadAction a, Link link)
    {
        string failed = T("Bajarilmadi", "Не получилось", "Didn’t work");
        // Nothing may be opened behind the lock screen.
        if (a.Kind is ActionKind.OpenApp or ActionKind.OpenUrl && Locked) return failed;
        switch (a.Kind)
        {
            case ActionKind.None: return T("Amal tanlanmagan", "Действие не выбрано", "No action set");
            case ActionKind.OpenApp: return string.IsNullOrEmpty(a.Value) ? T("Ilova tanlang", "Выберите приложение", "Choose an app") : Launch(a.Value) ? null : T("Ilova topilmadi", "Приложение не найдено", "App not found");
            case ActionKind.OpenUrl: return a.Url is not { } u ? T("Sayt manzili noto‘g‘ri", "Неверный адрес сайта", "Invalid website address") : Shell.Start("xdg-open", u.AbsoluteUri) ? null : failed;
            case ActionKind.Mute: return Volume.ToggleMute() is null ? T("Bu qurilmada ovozni o‘chirib bo‘lmaydi", "Звук этого устройства нельзя выключить", "This device can’t be muted") : null;
            case ActionKind.Lock: return Shell.Ask("loginctl", "lock-session") != null ? null : failed;
            case ActionKind.DisplayOff:
                Thread.Sleep(700); // the finger still has to be lifted, that would wake the screen again
                return Shell.Ask("gdbus", "call", "--session", "--dest", "org.gnome.ScreenSaver", "--object-path", "/org/gnome/ScreenSaver", "--method", "org.gnome.ScreenSaver.SetActive", "true") != null ? null : failed;
            case ActionKind.Clipboard or ActionKind.Emoji: return failed;
            default:
                if (a.Kind == ActionKind.QuickSettings && !HasQuickSettings.Value) return Shell.Start("gnome-control-center") ? null : failed;
                return link.Send("press " + a.Kind switch
                {
                    ActionKind.Snip => "snip", ActionKind.Screenshot => "shot", ActionKind.Desktop => "desktop", ActionKind.TaskView or ActionKind.Search => "overview",
                    ActionKind.QuickSettings => "quick", ActionKind.PlayPause => "playpause", ActionKind.NextTrack => "next", _ => "prev",
                }) ? null : failed;
        }
    }
    static bool Locked => Shell.Ask("gdbus", "call", "--session", "--dest", "org.gnome.ScreenSaver", "--object-path", "/org/gnome/ScreenSaver", "--method", "org.gnome.ScreenSaver.GetActive")?.Contains("true") == true;
    /// <summary>Ubuntu 22.04 has no quick settings, and the same keys open something else there: the settings are opened instead.</summary>
    static readonly Lazy<bool> HasQuickSettings = new(() => Shell.Ask("gsettings", "list-keys", "org.gnome.shell.keybindings") is not { } k || k.Contains("toggle-quick-settings"));
    static bool Launch(string what)
    {
        if (!what.EndsWith(".desktop")) return File.Exists(what) && Shell.Start(what);
        return Apps.Find(what) is { } f && Shell.Start("gio", "launch", f);
    }
}

sealed record AppEntry(string Name, string Path, string? Icon);

/// <summary>Installed programs as the desktop lists them (.desktop files).</summary>
static class Apps
{
    static IEnumerable<string> Data => new[] { Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData) }
        .Concat((Environment.GetEnvironmentVariable("XDG_DATA_DIRS") is { Length: > 0 } d ? d : "/usr/local/share:/usr/share").Split(':'))
        .Append("/var/lib/snapd/desktop").Append("/var/lib/flatpak/exports/share").Where(x => x.Length > 0).Distinct();

    /// <summary>A name such as org.gnome.TextEditor.desktop, or a full path.</summary>
    public static string? Find(string id) => id.StartsWith('/') ? File.Exists(id) ? id : null : Data.Select(d => System.IO.Path.Combine(d, "applications", id)).FirstOrDefault(File.Exists);

    public static AppEntry? Read(string file)
    {
        string? name = null, local = null, icon = null; bool app = true, inside = false;
        string lang = $"Name[{L.Current.ToString().ToLowerInvariant()}]";
        try
        {
            foreach (var l in File.ReadLines(file))
            {
                if (l.StartsWith('[')) { if (inside) break; inside = l.Trim() == "[Desktop Entry]"; continue; }
                int i = l.IndexOf('=');
                if (!inside || i < 0) continue;
                var (k, v) = (l[..i].Trim(), l[(i + 1)..].Trim());
                if (k == "Name") name = v; else if (k == lang) local = v; else if (k == "Icon") icon = v;
                else if (k is "NoDisplay" or "Hidden" && v == "true" || k == "Type" && v != "Application") app = false;
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
        return app && (local ?? name) is { } n ? new(n, file, icon) : null;
    }
    public static List<AppEntry> Installed() => Data.Select(d => System.IO.Path.Combine(d, "applications")).Where(Directory.Exists).SelectMany(d => Directory.EnumerateFiles(d, "*.desktop"))
        .DistinctBy(System.IO.Path.GetFileName).Select(Read).OfType<AppEntry>().OrderBy(a => a.Name, StringComparer.OrdinalIgnoreCase).ToList();

    static readonly Dictionary<string, SKImage?> icons = [];
    /// <summary>The program's own picture when it has a PNG; the drawn symbol is used otherwise.</summary>
    public static SKImage? Icon(PadAction a)
    {
        if (a.Kind != ActionKind.OpenApp || string.IsNullOrEmpty(a.Value) || !a.Value.EndsWith(".desktop")) return null;
        lock (icons)
        {
            if (icons.TryGetValue(a.Value, out var im)) return im;
            return icons[a.Value] = Find(a.Value) is { } f && Read(f)?.Icon is { Length: > 0 } n && Picture(n) is { } p ? SKImage.FromEncodedData(p) : null;
        }
    }
    static string? Picture(string n)
    {
        if (n.StartsWith('/')) return n.EndsWith(".png") && File.Exists(n) ? n : null;
        foreach (var d in Data)
        {
            foreach (var theme in (string[])["Yaru", "hicolor", "Adwaita"])
                foreach (var size in (string[])["64x64", "128x128", "48x48", "256x256", "48x48@2x", "512x512", "32x32"])
                    if (System.IO.Path.Combine(d, "icons", theme, size, "apps", n + ".png") is var f && File.Exists(f)) return f;
            if (System.IO.Path.Combine(d, "pixmaps", n + ".png") is var g && File.Exists(g)) return g;
        }
        return null;
    }
}

static class Autostart
{
    static string File => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "autostart", "paddeck.desktop");
    public static bool Installed => Environment.ProcessPath?.StartsWith("/opt/paddeck/") == true;
    public static bool Enabled
    {
        get => System.IO.File.Exists(File);
        set
        {
            try
            {
                if (!value) { System.IO.File.Delete(File); return; }
                Directory.CreateDirectory(Path.GetDirectoryName(File)!);
                System.IO.File.WriteAllText(File, $"[Desktop Entry]\nType=Application\nName=PadDeck\nIcon=paddeck\n{(Installed ? "TryExec=/usr/bin/paddeck\n" : "")}Exec=\"{(Installed ? "/usr/bin/paddeck" : Environment.ProcessPath)}\" --background\nX-GNOME-Autostart-enabled=true\n");
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
    }
}
