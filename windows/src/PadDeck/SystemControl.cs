using System.Diagnostics;
using System.IO;
using System.Management;
using System.Runtime.InteropServices;
using PadDraw;
using static PadDeck.Native;
using static PadDraw.L;

namespace PadDeck;

/// <summary>Master volume of the default playback device (Core Audio).</summary>
static class Volume
{
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class MMDeviceEnumerator;
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceEnumerator { [PreserveSig] int EnumAudioEndpoints(int flow, int mask, out nint list); [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IMMDevice? dev); }
    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDevice { [PreserveSig] int Activate(in Guid iid, int ctx, nint p, [MarshalAs(UnmanagedType.IUnknown)] out object? o); }
    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioEndpointVolume
    {
        [PreserveSig] int RegisterControlChangeNotify(nint n); [PreserveSig] int UnregisterControlChangeNotify(nint n); [PreserveSig] int GetChannelCount(out uint n);
        [PreserveSig] int SetMasterVolumeLevel(float db, in Guid ctx); [PreserveSig] int SetMasterVolumeLevelScalar(float v, in Guid ctx);
        [PreserveSig] int GetMasterVolumeLevel(out float db); [PreserveSig] int GetMasterVolumeLevelScalar(out float v);
        [PreserveSig] int SetChannelVolumeLevel(uint c, float db, in Guid ctx); [PreserveSig] int SetChannelVolumeLevelScalar(uint c, float v, in Guid ctx);
        [PreserveSig] int GetChannelVolumeLevel(uint c, out float db); [PreserveSig] int GetChannelVolumeLevelScalar(uint c, out float v);
        [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool m, in Guid ctx); [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool m);
    }

    /// <summary>Looked up every time, so switching to headphones needs no special care.</summary>
    static R? With<R>(Func<IAudioEndpointVolume, R?> f) where R : struct
    {
        object? en = null, o = null; IMMDevice? dev = null;
        try
        {
            en = new MMDeviceEnumerator();
            if (((IMMDeviceEnumerator)en).GetDefaultAudioEndpoint(0, 1, out dev) != 0 || dev is null) return null;
            if (dev.Activate(typeof(IAudioEndpointVolume).GUID, 23, 0, out o) != 0 || o is null) return null;
            return f((IAudioEndpointVolume)o);
        }
        catch (Exception e) when (e is COMException or InvalidCastException) { return null; }
        finally { foreach (var x in new[] { o, dev, en }) if (x != null) Marshal.ReleaseComObject(x); }
    }

    public static double? Get() => With<double>(v => v.GetMasterVolumeLevelScalar(out float x) == 0 ? x : null);
    public static bool? Muted => With<bool>(v => v.GetMute(out bool m) == 0 ? m : null);
    /// <summary>What the user hears: 0 while muted.</summary>
    public static double? Heard() => With<double>(v => v.GetMasterVolumeLevelScalar(out float x) != 0 ? null : v.GetMute(out bool m) == 0 && m ? 0 : x);
    /// <summary>Turning the volume up also takes the mute off.</summary>
    public static bool Set(double x) => With<bool>(v =>
    {
        if (x > 0 && v.GetMute(out bool m) == 0 && m) v.SetMute(false, Guid.Empty);
        return v.SetMasterVolumeLevelScalar((float)Math.Clamp(x, 0, 1), Guid.Empty) == 0;
    }) == true;
    public static bool SetMute(bool on) => With<bool>(v => v.SetMute(on, Guid.Empty) == 0) == true;
    /// <summary>Returns the new state, null when there is nothing to mute.</summary>
    public static bool? ToggleMute() => With<bool>(v => v.GetMute(out bool m) == 0 && v.SetMute(!m, Guid.Empty) == 0 ? !m : null);
}

/// <summary>The laptop's own screen through WMI; external monitors through DDC/CI when there is no built-in one. Slow calls: background only.</summary>
static class Brightness
{
    static bool? wmi;

    public static double? Get()
    {
        if (wmi != false)
        {
            try
            {
                using var q = new ManagementObjectSearcher(@"root\wmi", "SELECT CurrentBrightness FROM WmiMonitorBrightness WHERE Active=TRUE");
                foreach (ManagementBaseObject o in q.Get()) using (o) { wmi = true; return Convert.ToByte(o["CurrentBrightness"]) / 100.0; }
            }
            catch (Exception e) when (e is ManagementException or COMException or UnauthorizedAccessException) { }
        }
        double? r = null;
        Monitors(h => { if (r is null && GetMonitorBrightness(h, out uint a, out uint c, out uint b) && b > a) r = (c - (double)a) / (b - a); });
        return r;
    }

    public static bool Set(double v)
    {
        try
        {
            using var q = new ManagementObjectSearcher(@"root\wmi", "SELECT * FROM WmiMonitorBrightnessMethods WHERE Active=TRUE");
            bool any = false;
            foreach (ManagementObject o in q.Get()) using (o) { o.InvokeMethod("WmiSetBrightness", [0u, (byte)Math.Round(Math.Clamp(v, 0, 1) * 100)]); any = true; }
            if (any) return true;
        }
        catch (Exception e) when (e is ManagementException or COMException or UnauthorizedAccessException) { }
        bool ok = false;
        Monitors(h => { if (GetMonitorBrightness(h, out uint a, out _, out uint b) && b > a) ok |= SetMonitorBrightness(h, a + (uint)Math.Round(v * (b - a))); });
        return ok;
    }

    /// <summary>A closed lid or a plugged monitor changes which way works.</summary>
    public static void Forget() => wmi = null;

    static void Monitors(Action<nint> f)
    {
        foreach (var s in System.Windows.Forms.Screen.AllScreens)
        {
            var m = MonitorFromPoint(new() { X = s.Bounds.X + 1, Y = s.Bounds.Y + 1 }, 2);
            if (!GetNumberOfPhysicalMonitorsFromHMONITOR(m, out uint n) || n == 0) continue;
            var a = new PHYSICAL_MONITOR[n];
            if (!GetPhysicalMonitorsFromHMONITOR(m, n, a)) continue;
            foreach (var p in a) { try { f(p.h); } finally { DestroyPhysicalMonitor(p.h); } }
        }
    }
}

/// <summary>Writes levels in the background, always only the newest one, so a slow monitor never lags behind the finger.</summary>
sealed class LevelWriter
{
    readonly Lock gate = new();
    readonly Dictionary<PadCore.Zone, double> next = [];
    bool running;

    public void Write(PadCore.Zone z, double v)
    {
        lock (gate) { next[z] = v; if (running) return; running = true; }
        ThreadPool.QueueUserWorkItem(_ =>
        {
            while (true)
            {
                KeyValuePair<PadCore.Zone, double> x;
                lock (gate) { if (next.Count == 0) { running = false; return; } x = next.First(); next.Remove(x.Key); }
                if (x.Key == PadCore.Zone.Volume) Volume.Set(x.Value); else Brightness.Set(x.Value);
            }
        });
    }
    public bool Busy { get { lock (gate) return running; } }
}

static class Actions
{
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(nint h);
    [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int pid);

    /// <summary>These need the panel off the screen first, otherwise it would be in the picture.</summary>
    public static bool HidesPanel(ActionKind k) => k is ActionKind.Snip or ActionKind.Screenshot;

    /// <summary>Returns the error text, or null on success.</summary>
    public static string? Run(PadAction a, nint ownWindow)
    {
        string failed = T("Bajarilmadi", "Не получилось", "Didn’t work");
        bool Press(params int[] k) => Keys.Press(k);
        switch (a.Kind)
        {
            case ActionKind.None: return T("Amal tanlanmagan", "Действие не выбрано", "No action set");
            case ActionKind.OpenApp: return string.IsNullOrEmpty(a.Value) ? T("Ilova tanlang", "Выберите приложение", "Choose an app") : Launch(a.Value, ownWindow) ? null : T("Ilova topilmadi", "Приложение не найдено", "App not found");
            case ActionKind.OpenUrl: return a.Url is not { } u ? T("Sayt manzili noto‘g‘ri", "Неверный адрес сайта", "Invalid website address") : Launch(u.AbsoluteUri, ownWindow) ? null : failed;
            case ActionKind.Mute: return Volume.ToggleMute() is null ? T("Bu qurilmada ovozni o‘chirib bo‘lmaydi", "Звук этого устройства нельзя выключить", "This device can’t be muted") : null;
            case ActionKind.Lock: return LockWorkStation() ? null : failed;
            case ActionKind.DisplayOff: DisplayOff(ownWindow); return null;
            default:
                return (a.Kind switch
                {
                    ActionKind.Snip => Press(Keys.Win, Keys.Shift, 'S'),
                    ActionKind.Screenshot => Press(Keys.Win, Keys.PrtSc),
                    ActionKind.Desktop => Press(Keys.Win, 'D'),
                    ActionKind.TaskView => Press(Keys.Win, 0x09),
                    ActionKind.Search => Press(Keys.Win, 'S'),
                    ActionKind.QuickSettings => Press(Keys.Win, 'A'),
                    ActionKind.Clipboard => Press(Keys.Win, 'V'),
                    ActionKind.Emoji => Press(Keys.Win, 0xBE),
                    ActionKind.PlayPause => Press(Keys.PlayPause),
                    ActionKind.NextTrack => Press(Keys.NextTrack),
                    _ => Press(Keys.PrevTrack),
                }) ? null : failed;
        }
    }

    static bool Launch(string what, nint own)
    {
        // Windows keeps apps started from the background behind other windows. After our own input event we may pass the focus on.
        Keys.Press(0xE8); // an unassigned key
        SetForegroundWindow(own);
        AllowSetForegroundWindow(-1);
        try
        {
            using var p = what.StartsWith("shell:", StringComparison.OrdinalIgnoreCase)
                ? Process.Start(new ProcessStartInfo("explorer.exe") { ArgumentList = { what } })
                : Process.Start(new ProcessStartInfo(what) { UseShellExecute = true });
            return true;
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or FileNotFoundException or InvalidOperationException) { return false; }
    }

    static async void DisplayOff(nint own)
    {
        await Task.Delay(700); // the finger and the key still have to be lifted, that would wake the screen again
        PostMessage(own, 0x0112, 0xF170, 2);
    }
}
