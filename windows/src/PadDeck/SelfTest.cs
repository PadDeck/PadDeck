using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using PadCore;
using PadDraw;
using SkiaSharp;
using static PadDeck.Native;

namespace PadDeck;

/// <summary>Runs the real app against real Windows: hooks, keys, panel, windows. Fingers are the only simulated part.</summary>
static class SelfTest
{
    static readonly List<string> log = [];
    static int failed;
    static string dir = "";
    static void Check(bool ok, string what) { if (!ok) failed++; Line($"{(ok ? "ok  " : "FAIL")} {what}"); }
    static void Line(string s) { log.Add(s); File.WriteAllLines(Path.Combine(dir, "report.txt"), log); }

    /// <summary>Keys as a keyboard would send them: without our mark, so the hook treats them as the user's.</summary>
    static unsafe void Real(int vk, bool down, bool ext = false, int scan = 0)
    {
        var i = new INPUT { type = 1 };
        i.u.ki = new() { wVk = (ushort)vk, wScan = (ushort)scan, dwFlags = (ext ? 1u : 0) | (down ? 0u : 2) };
        SendInput(1, &i, sizeof(INPUT));
    }
    static void Trigger(bool down) => Real(0xA3, down, true, 0x1D);
    static unsafe void Mouse(int dx, int dy, uint flags = 1, uint data = 0) { var i = new INPUT(); i.u.mi = new() { dx = dx, dy = dy, dwFlags = flags, mouseData = data }; SendInput(1, &i, sizeof(INPUT)); }
    static Task Wait(int ms) => Task.Delay(ms);

    static unsafe bool Sizes() => sizeof(HIDP_VALUE_CAPS) == 72 && sizeof(HIDP_CAPS) == 64 && sizeof(RID_DEVICE_INFO) == 32 && sizeof(RAWINPUTHEADER) == 24 && sizeof(RAWINPUTDEVICELIST) == 16 && sizeof(RAWINPUTDEVICE) == 16
        && sizeof(INPUT) == 40 && sizeof(KBDLLHOOKSTRUCT) == 24 && sizeof(MSLLHOOKSTRUCT) == 32 && Marshal.SizeOf<WNDCLASSEX>() == 80 && sizeof(BLENDFUNCTION) == 4 && sizeof(MONITORINFO) == 40;

    static void Shot(string name)
    {
        var s = System.Windows.Forms.Screen.PrimaryScreen!.Bounds;
        using var b = HudWindow.Grab(s.X, s.Y, s.Width, s.Height);
        if (b is null) { Line($"     no screen picture for {name}"); return; }
        using var d = b.Encode(SKEncodedImageFormat.Png, 90);
        using var f = File.Create(Path.Combine(dir, name + ".png"));
        d.SaveTo(f);
    }
    /// <summary>A window exactly as it looks on the screen.</summary>
    static System.Windows.Controls.ComboBox? FindCombo(DependencyObject o)
    {
        if (o is System.Windows.Controls.ComboBox b) return b;
        for (int i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(o); i++) if (FindCombo(System.Windows.Media.VisualTreeHelper.GetChild(o, i)) is { } r) return r;
        return null;
    }
    static void Snap(Window w, string name)
    {
        var e = (FrameworkElement)w.Content;
        var a = w.PointToScreen(new(0, 0)); var b = w.PointToScreen(new(e.ActualWidth + e.Margin.Left + e.Margin.Right, e.ActualHeight + e.Margin.Top + e.Margin.Bottom));
        int x = (int)Math.Min(a.X, b.X), y = (int)Math.Min(a.Y, b.Y) - 34;
        using var m = HudWindow.Grab(Math.Max(0, x), Math.Max(0, y), (int)Math.Abs(b.X - a.X), (int)Math.Abs(b.Y - a.Y) + 34);
        if (m is null) return;
        using var d = m.Encode(SKEncodedImageFormat.Png, 90);
        using var f = File.Create(Path.Combine(dir, name + ".png"));
        d.SaveTo(f);
    }

    public static int Run(Application app, string folder)
    {
        dir = folder;
        Directory.CreateDirectory(dir);
        app.DispatcherUnhandledException += (_, e) => { Check(false, "unhandled: " + e.Exception); e.Handled = true; };
        app.Startup += async (_, _) =>
        {
            try { await All(); } catch (Exception e) { Check(false, "stopped: " + e); }
            Line(failed == 0 ? "ALL PASSED" : $"{failed} FAILED");
            app.Shutdown(failed == 0 ? 0 : 1);
        };
        return app.Run();
    }

    static async Task All()
    {
        var c = new Controller { Persists = false };
        List<PadAction> done = []; List<int> seeks = [];
        c.DryRun = done.Add; c.SeekSink = seeks.Add;
        c.Start(new Settings { Language = Lang.En, Trigger = TriggerKey.RightCtrl });
        await Wait(700);
        Line(App.Details(c));
        Check(Sizes(), "structures have the sizes of the Windows headers");
        Check(c.Input.Failure is null, "input thread started, raw touchpad input registered");
        Check(c.Input.Running, "keyboard hook installed");

        // A window that records what other apps would receive.
        List<string> got = [];
        var box = new TextBox { AcceptsReturn = true };
        var w = new Window { Title = "target", Width = 420, Height = 200, Left = 20, Top = 20, Content = box, Topmost = true };
        w.PreviewKeyDown += (_, e) => { if (!e.IsRepeat || (e.Key is System.Windows.Input.Key.RightCtrl && !got.Contains("+RightCtrl"))) got.Add((e.IsRepeat ? "*" : "+") + (e.Key == System.Windows.Input.Key.System ? e.SystemKey : e.Key)); };
        w.PreviewKeyUp += (_, e) => got.Add("-" + (e.Key == System.Windows.Input.Key.System ? e.SystemKey : e.Key));
        w.Show(); w.Activate(); box.Focus();
        await Wait(400);
        Check(w.IsActive, "test window has the focus");

        Real('A', true); Real('A', false); await Wait(150);
        Check(got.SequenceEqual(["+A", "-A"]), "ordinary typing is untouched: " + string.Join(" ", got)); got.Clear();

        Trigger(true); await Wait(60); Trigger(false); await Wait(200);
        Check(!c.IsOpen && got.SequenceEqual(["+RightCtrl", "-RightCtrl"]), "quick tap of Ctrl reaches the app: " + string.Join(" ", got)); got.Clear();

        box.Text = "salom"; box.SelectAll(); Clipboard.Clear();
        Trigger(true); await Wait(40); Real('C', true); await Wait(40); Real('C', false); Trigger(false); await Wait(250);
        Check(Clipboard.GetText() == "salom", "Ctrl+C with the trigger key copies: " + string.Join(" ", got)); got.Clear();
        Check((GetAsyncKeyState(0xA3) & 0x8000) == 0 && (GetAsyncKeyState('C') & 0x8000) == 0, "no key is left stuck");

        GetCursorPos(out var p0); Mouse(30, 20); await Wait(80); GetCursorPos(out var p1);
        Check(p1.X != p0.X, "pointer moves normally");
        Trigger(true); await Wait(350);
        Check(c.IsOpen, "holding the key opens the panel");
        Check(c.Hud.Visible, "panel is on screen");
        Check(w.IsActive, "panel does not take the focus");
        c.Input.Inject([new(7, new(0.5, 0.5), true)]); await Wait(60);
        GetCursorPos(out p0); Mouse(40, 40); await Wait(80); GetCursorPos(out p1);
        Check(p1.X == p0.X && p1.Y == p0.Y, "a finger on the touchpad does not move the pointer while the panel is open");
        c.Input.Inject([]); await Wait(700);
        Mouse(-20, -20); await Wait(80); GetCursorPos(out p1);
        Check(p1.X != p0.X && c.IsOpen, "a separate mouse still moves it");
        Shot("panel-open");

        async Task Swipe(params (double X, double Y)[] pts)
        {
            bool first = true;
            foreach (var (x, y) in pts) { c.Input.Inject([new(7, new(x, y), first)]); first = false; await Wait(16); }
            await Wait(60); c.Input.Inject([]); await Wait(60);
        }
        await Swipe((0.5, 0.9));
        Check(done.Count == 1 && done[0].Kind == ActionKind.Desktop, "middle button: " + string.Join(",", done.Select(d => d.Kind)));
        await Swipe((0.3, 0.1), (0.4, 0.1), (0.5, 0.1), (0.6, 0.1));
        Check(seeks.Count is 3 or 4 && seeks.All(x => x == 1), "video strip: " + string.Join(",", seeks));
        done.Clear();
        await Swipe([.. Enumerable.Range(0, 40).Select(i => { double a = Math.PI / 2 - i / 38.0 * 2 * Math.PI; return (0.5 + 0.11 * Math.Cos(a), 0.49 + 0.18 * Math.Sin(a)); })]);
        Check(done.Count == 1 && done[0].Kind == ActionKind.TaskView, "circle: " + string.Join(",", done.Select(d => d.Kind)));
        Check(c.State.Content.Text.Contains("Task View"), "result is shown: " + c.State.Content.Text);
        got.Clear();
        Trigger(false); await Wait(100);
        Check(!c.IsOpen, "letting go closes the panel");
        await Wait(900);
        Check(!c.Hud.Visible, "panel is gone"); Check(got.Count == 0, "apps saw nothing: " + string.Join(" ", got));
        GetCursorPos(out p0); Mouse(-30, -30); await Wait(80); GetCursorPos(out p1);
        Check(p1.X != p0.X, "pointer moves again");
        done.Clear(); await Swipe((0.5, 0.9)); Check(done.Count == 0, "touchpad does nothing while the panel is closed");

        Trigger(true); await Wait(300); Real(0x1B, true); Real(0x1B, false); await Wait(80);
        Check(!c.IsOpen && got.All(x => !x.Contains("Escape")), "Esc cancels: " + string.Join(" ", got)); Trigger(false); await Wait(200);
        Real(0x1B, true); Real(0x1B, false); await Wait(80); Check(got.Contains("+Escape") && got.Contains("-Escape"), "Esc works as usual afterwards");

        // With a separate mouse Ctrl+click and Ctrl+wheel must stay what they are everywhere.
        foreach (uint flag in (uint[])[0x800, 2, 0x800])
        {
            // The click of the round before may have landed on another window and taken the focus.
            w.Activate(); box.Focus(); await Wait(300); Check(w.IsActive, "test window has the focus again");
            got.Clear(); Trigger(true); await Wait(700); bool open = c.IsOpen;
            Mouse(0, 0, flag, flag == 2 ? 0u : 120u); await Wait(200); bool down = (GetAsyncKeyState(0xA3) & 0x8000) != 0;
            Check(open && !c.IsOpen && down && got.Any(x => x is "+RightCtrl" or "*RightCtrl"), $"mouse {(flag == 2 ? "click" : "wheel")} gives Ctrl back: opened {open}, still open {c.IsOpen}, Ctrl down {down}, " + string.Join(" ", got));
            if (flag == 2) Mouse(0, 0, 4);
            Trigger(false); await Wait(300); Check((GetAsyncKeyState(0xA3) & 0x8000) == 0, "and Ctrl is not stuck");
        }

        // Volume: only where the machine has a sound device.
        Line($"     sound device: {Volume.Get()?.ToString("0.00") ?? "none"}, brightness: {Brightness.Get()?.ToString("0.00") ?? "none"}");
        Trigger(true); await Wait(300);
        double? before = Volume.Get();
        if (before is { } v0)
        {
            Volume.Set(0.5); await Wait(50);
            await Swipe([.. Enumerable.Range(0, 20).Select(i => (0.95, 0.4 + i * 0.01))]);
            Check(Volume.Get() is > 0.6 and < 0.75, "volume follows the finger: " + Volume.Get());
            var m = Volume.ToggleMute(); Check(Volume.Muted == m, "mute"); Check(Volume.ToggleMute() == !m, "unmute"); Volume.Set(v0);
        }
        else { c.Input.Inject([new(7, new(0.95, 0.5), true)]); await Wait(60); Check(c.State.Content is { Kind: ContentKind.Message, Ok: false }, "no sound device is reported: " + c.State.Content.Text); c.Input.Inject([]); }
        Trigger(false); await Wait(500);

        // Every design on the real screen, with timing.
        c.WorstFrameMs = 0;
        List<string> times = [];
        foreach (var st in Enum.GetValues<PadStyle>())
        {
            c.Settings = c.Settings with { Style = st };
            Trigger(true); await Wait(300);
            c.WorstFrameMs = 0;
            c.Input.Inject([new(7, new(st == PadStyle.Rgb ? 0.35 : 0.35, st == PadStyle.Rgb ? 0.1 : 0.9), true)]);
            await Wait(250);
            Shot("design-" + ((int)st + 1) + "-" + st);
            times.Add($"{st} open {c.LastOpenMs:0} ms, frame {c.WorstFrameMs:0} ms");
            Check(c.Hud.Visible && c.LastOpenMs < 250, $"{st} opens fast enough");
            c.Input.Inject([]); Trigger(false); await Wait(700);
        }
        Line("     " + string.Join("\n     ", times));

        // The other keys. AltGr sends a fake left Ctrl first.
        foreach (var k in Enum.GetValues<TriggerKey>())
        {
            c.Settings = c.Settings with { Trigger = k };
            await Wait(60);
            bool caps = (GetKeyState(0x14) & 1) != 0;
            if (k == TriggerKey.RightAlt) Real(0xA2, true, false, 0x1D);
            Real(k.Vk(), true, k is TriggerKey.RightAlt or TriggerKey.RightCtrl); await Wait(300);
            bool open = c.IsOpen;
            Real(k.Vk(), false, k is TriggerKey.RightAlt or TriggerKey.RightCtrl);
            if (k == TriggerKey.RightAlt) Real(0xA2, false, false, 0x1D);
            await Wait(250);
            // A plain left Ctrl before right Alt is "another modifier held" and must not open the panel.
            Check(k == TriggerKey.RightAlt ? !open : open, $"{k} {(k == TriggerKey.RightAlt ? "with Ctrl held stays Ctrl+Alt" : "opens")}");
            Check(!c.IsOpen && (GetKeyState(0x14) & 1) != 0 == caps, $"{k} closes, Caps Lock unchanged");
        }
        c.Settings = c.Settings with { Trigger = TriggerKey.RightAlt }; await Wait(60);
        Real(0xA5, true, true); await Wait(300); Check(c.IsOpen, "RightAlt alone opens"); Real(0xA5, false, true); await Wait(300);
        c.Settings = c.Settings with { Trigger = TriggerKey.RightCtrl, Enabled = false }; await Wait(80);
        Trigger(true); await Wait(300); Check(!c.IsOpen, "switched off: nothing happens"); Trigger(false);
        c.Settings = c.Settings with { Enabled = true, Style = PadStyle.Fluent }; await Wait(100);
        for (int i = 0; i < 25; i++) { Trigger(true); await Wait(i % 5 * 45); Trigger(false); await Wait(i % 3 * 30); }
        await Wait(1000);
        Check(!c.IsOpen && !c.Hud.Visible && (GetAsyncKeyState(0xA3) & 0x8000) == 0, "25 fast presses leave nothing behind");

        // Windows of the app.
        w.Topmost = false; w.WindowState = WindowState.Minimized;
        foreach (var pg in Enum.GetValues<Page>())
        {
            var s = new SettingsWindow(c, new Updater(c, () => false, () => { })) { Topmost = true };
            s.Show(); s.Show(pg); await Wait(500);
            Snap(s, "settings-" + pg);
            Check(s.IsVisible, "settings page " + pg); s.Close();
        }
        foreach (var l in new[] { Lang.Uz, Lang.Ru, Lang.Ar, Lang.Ja })
        {
            c.Settings = c.Settings with { Language = l };
            var s = new SettingsWindow(c, new Updater(c, () => false, () => { })) { Topmost = true }; s.Show(); await Wait(500); Snap(s, "settings-" + l); s.Close();
            Trigger(true); await Wait(300); Shot("panel-" + l); Trigger(false); await Wait(400);
        }
        c.Settings = c.Settings with { Language = Lang.En };
        Application.Current.ThemeMode = ThemeMode.Dark;
        var dark = new SettingsWindow(c, new Updater(c, () => false, () => { })) { Topmost = true }; dark.Show(); await Wait(500); Snap(dark, "dark-General"); dark.Show(Page.Buttons); await Wait(400); Snap(dark, "dark-Buttons"); dark.Close();
        Application.Current.ThemeMode = ThemeMode.System;
        var up = new Updater(c, () => false, () => { });
        var next = new Release("9.9.9", null, "", "");
        var ab = new SettingsWindow(c, up) { Topmost = true }; ab.Show(); await Wait(400);
        ab.Logo.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); await Wait(400);
        Check(ab.AboutCard.IsVisible, "a click on the logo opens the version card"); Shot("version-idle");
        foreach (var (st, r, why) in new[] { (UpdateStep.UpToDate, null, ""), (UpdateStep.Available, next, ""), (UpdateStep.Working, next, ""), (UpdateStep.Failed, null, "Couldn’t connect") })
        { up.Pretend(st, r, why); await Wait(300); Shot("version-" + st); }
        ab.Close(); await Wait(100);
        foreach (var l in new[] { Lang.En, Lang.Uz, Lang.De, Lang.Ar })
        {
            c.Settings = c.Settings with { Language = l }; up.Pretend(UpdateStep.Available, next);
            var rq = new RequiredWindow(up); rq.Show(); await Wait(400); Snap(rq, "required-" + l); Check(rq.IsVisible, "required update window " + l); rq.Close();
        }
        foreach (var l in new[] { Lang.En, Lang.Uz, Lang.De, Lang.Ar })
        {
            c.Settings = c.Settings with { Language = l };
            var sp = new SupportWindow(); sp.Show(); await Wait(400); Snap(sp, "support-" + l); Check(sp.IsVisible && !sp.IsActive, "support window does not take the keyboard " + l); sp.Close();
        }
        c.Settings = c.Settings with { Language = Lang.En };
        c.Blocked = true; await Wait(80); Trigger(true); await Wait(300); Check(!c.IsOpen, "a required update stops the panel"); Trigger(false); await Wait(150);
        c.Blocked = false; await Wait(80); Trigger(true); await Wait(300); Check(c.IsOpen, "and it works again afterwards"); Trigger(false); await Wait(400);
        foreach (var l in new[] { Lang.En, Lang.Uz, Lang.De, Lang.Ar })
        {
            c.Settings = c.Settings with { Language = l, KeyTipShown = false, Trigger = TriggerKey.LeftCtrl };
            var kt = new SettingsWindow(c, up) { Topmost = true }; kt.Show(); kt.ShowKeyTip(); await Wait(600);
            Snap(kt, "keytip-" + l);
            var row = kt.KeyRow.TransformToVisual(kt.Tip!).TransformBounds(new Rect(kt.KeyRow.RenderSize));
            Check(row.Top > 0 && row.Bottom < kt.Tip!.ActualHeight, $"hint {l}: the row is on screen");
            Check(kt.Tip!.InputHitTest(new(row.X + row.Width / 2, row.Y + row.Height / 2)) is null && kt.Tip!.InputHitTest(new(row.X + 20, row.Y - 20)) != null, $"hint {l}: only the row can be clicked");
            if (l == Lang.En) FindCombo(kt.KeyRow)!.SelectedIndex = Array.IndexOf(Enum.GetValues<TriggerKey>(), TriggerKey.RightShift); else ((System.Windows.Controls.StackPanel)kt.Tip!.Children.OfType<System.Windows.Controls.Border>().First().Child).Children.OfType<System.Windows.Controls.Button>().First().RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            await Wait(300);
            Check(kt.Tip is null && c.Settings.KeyTipShown && (l != Lang.En || c.Settings.Trigger == TriggerKey.RightShift), $"hint {l}: goes away and is remembered");
            kt.Close(); await Wait(100);
        }
        c.Settings = c.Settings with { Language = Lang.En, Trigger = TriggerKey.RightCtrl };
        var wel = new WelcomeWindow(c) { Topmost = true }; wel.Show(); await Wait(500); Snap(wel, "welcome"); Check(wel.IsVisible, "language window"); wel.Close();
        await Memory(c, up, () => Swipe((0.95, 0.2), (0.95, 0.8)));
        var apps = AppIcons.Installed();
        Check(apps.Count > 5 && apps.Any(a => AppIcons.Load(a.Path, 48) != null), $"app list with icons: {apps.Count} apps");
        var pick = new AppPicker { Topmost = true, WindowStartupLocation = WindowStartupLocation.CenterScreen }; pick.Show(); await Wait(1500); Snap(pick, "app-picker"); pick.Close();
        w.Close();

        // The real actions, last because they rearrange the desktop.
        c.DryRun = null;
        c.Settings = c.Settings with { Buttons = Settings.DefaultButtons };
        async Task Press(int i) { Trigger(true); await Wait(300); await Swipe((0.155 + 0.69 * (i + 0.5) / 5, 0.9)); Trigger(false); }
        await Press(0); await Wait(2500);
        var np = Process.GetProcessesByName("notepad");
        Check(np.Length > 0, "Notepad opens");
        Check(np.Any(x => x.MainWindowHandle == GetForegroundWindow()), "Notepad is in front"); Shot("action-notepad");
        await Press(2); await Wait(1200); Shot("action-desktop");
        Check(np.All(x => x.MainWindowHandle != GetForegroundWindow()), "Show desktop works");
        foreach (var x in np) { try { x.Kill(); } catch (InvalidOperationException) { } }
        c.Settings = c.Settings with { Shapes = new() { [PadShape.Circle] = new(ActionKind.TaskView) } };
        Autostart.Enabled = true; Check(Autostart.Enabled, "start with Windows on"); Autostart.Enabled = false; Check(!Autostart.Enabled, "start with Windows off");
        c.Stop();
        Check(true, "clean stop");
    }
    /// <summary>What Task Manager would show, in MB, after everything that can be freed has been.</summary>
    static double Used()
    {
        GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
        using var p = Process.GetCurrentProcess();
        return p.PrivateMemorySize64 / 1048576.0;
    }
    /// <summary>Opens the panel and the settings again and again: neither may keep more memory each time, nor windows or drawing handles.</summary>
    static async Task Memory(Controller c, Updater up, Func<Task> swipe)
    {
        List<double> marks = []; double top = 0;
        int Handles() => GetGuiResources(GetCurrentProcess(), 0) + GetGuiResources(GetCurrentProcess(), 1);
        int handles = 0;
        for (int n = 0; n < 150; n++)
        {
            Trigger(true); await Wait(200);
            await swipe();
            Trigger(false); await Wait(60);
            using (var p = Process.GetCurrentProcess()) top = Math.Max(top, p.PrivateMemorySize64 / 1048576.0);
            if (n % 30 == 29) { await Wait(300); marks.Add(Used()); if (n == 59) handles = Handles(); }
        }
        Line($"     memory every 30 openings: {string.Join(", ", marks.Select(m => $"{m:0}"))} MB, at most {top:0} MB");
        Check(marks[^1] - marks[1] < 25 && top < 600, "150 openings of the panel do not keep memory");
        Check(Handles() - handles < 40, $"nor handles: {handles} -> {Handles()}");
        Trigger(true); await Wait(400); double a = Used(); await Wait(8000); double b = Used(); Trigger(false); await Wait(300);
        Check(b - a < 15, $"nor does a panel left open: {a:0} -> {b:0} MB");
        List<double> win = [];
        for (int i = 0; i < 6; i++) { for (int k = 0; k < 4; k++) { var s = new SettingsWindow(c, up); s.Show(); await Wait(150); s.Close(); await Wait(40); } win.Add(Used()); }
        Line($"     memory every 4 settings windows: {string.Join(", ", win.Select(m => $"{m:0}"))} MB");
        Check(win[^1] - win[1] < 40, "opening the settings does not keep memory");
    }
    [DllImport("user32.dll")] static extern int GetGuiResources(nint process, int kind);
    [DllImport("kernel32.dll")] static extern nint GetCurrentProcess();
    [DllImport("user32.dll")] static extern short GetKeyState(int vk);
}
