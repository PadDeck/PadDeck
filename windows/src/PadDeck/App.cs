using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using PadDraw;
using Forms = System.Windows.Forms;
using static PadDraw.L;

namespace PadDeck;

static class App
{
    public static string Version => Assembly.GetExecutingAssembly().GetName().Version!.ToString(3);
    public static readonly BitmapSource Logo = LoadLogo();
    static BitmapSource LoadLogo()
    {
        var b = new BitmapImage();
        b.BeginInit(); b.StreamSource = Application.GetResourceStream(new Uri("pack://application:,,,/PadDeck;component/Assets/logo.png")).Stream; b.CacheOption = BitmapCacheOption.OnLoad; b.EndInit();
        b.Freeze();
        return b;
    }

    static Controller c = null!;
    static Forms.NotifyIcon? tray;
    static Window? window;
    static RequiredWindow? required;
    static SupportWindow? support;
    public static Updater Updates { get; private set; } = null!;
    static bool AnyWindow => Application.Current.Windows.OfType<Window>().Any(w => w.IsVisible);

    public static string Details(Controller c) =>
        $"PadDeck {Version}\nWindows {Environment.OSVersion.Version} {System.Runtime.InteropServices.RuntimeInformation.OSArchitecture}\nKey hook: {(c.Input.Running ? "on" : "off")}{(c.Input.Failure is { } f ? $" ({f.Message})" : "")}\nTouchpads: {c.Input.Pad.Count}, reports: {c.Input.Pad.Reports}\n{c.Input.Pad.Describe()}";

    [STAThread]
    static int Main(string[] args)
    {
        if (args is ["--replace", var pid, var target, var how]) return Updater.Replace(pid, target, how);
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.ThemeMode = ThemeMode.System;
        if (args is ["--selftest", var dir, ..]) return SelfTest.Run(app, dir);

        Updater.Finish(args);
        using var mutex = new Mutex(true, @"Local\PadDeck.Running", out bool first);
        using var wake = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\PadDeck.Show");
        using var quit = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\PadDeck.Quit");
        if (args.Contains("--quit")) { if (!first) quit.Set(); return 0; }
        if (!first) { wake.Set(); return 0; }

        c = new Controller();
        var s = Settings.Load(Controller.File);
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Log(e.ExceptionObject);
        app.DispatcherUnhandledException += (_, e) => { Log(e.Exception); e.Handled = true; };
        c.Start(s);
        Autostart.Repair();
        Updater.Tidy();
        Updates = new(c, () => AnyWindow, app.Shutdown) { Stuck = args.Contains("--update-failed") };
        Updates.Stopped += () => ShowRequired(false);
        Updates.Changed += () => { if (!Updates.Blocked) required?.Close(); };
        if (Array.IndexOf(args, "--update-test") is var ut and >= 0) Updates.Rehearse(args[ut + 1], args[ut + 2]);
        Updates.Start();
        // Only once and only for the installed copy; afterwards the user's own choice stands.
        if (!s.AutostartApplied && Autostart.Installed()) { Autostart.Enabled = true; c.Settings = c.Settings with { AutostartApplied = true }; }

        var w1 = ThreadPool.RegisterWaitForSingleObject(wake, (_, _) => app.Dispatcher.BeginInvoke(Open), null, -1, false);
        var w2 = ThreadPool.RegisterWaitForSingleObject(quit, (_, _) => app.Dispatcher.BeginInvoke(app.Shutdown), null, -1, false);
        MakeTray(app);
        // The app can stay open for weeks, so the clock is looked at now and then as well.
        new DispatcherTimer(TimeSpan.FromHours(1), DispatcherPriority.Background, (_, _) => AskSupport(false), app.Dispatcher).Start();
        if (s.Language is null) { window = new WelcomeWindow(c); window.Closed += (_, _) => { window = null; Open(); }; window.Show(); window.Activate(); }
        else if (!args.Contains("--background")) Open();
        app.Exit += (_, _) => { w1.Unregister(null); w2.Unregister(null); if (tray != null) { tray.Visible = false; tray.Dispose(); } c.Stop(); };
        return app.Run();
    }

    static void ShowRequired(bool front)
    {
        if (required is null) { required = new RequiredWindow(Updates) { ShowActivated = front }; required.Closed += (_, _) => required = null; required.Show(); }
        if (front) required.Activate();
    }
    static void AskSupport(bool now)
    {
        if (!now && (Updates.Blocked || c.IsOpen || !c.Persists || c.Settings.Language is null || !c.Settings.KeyTipShown || window is WelcomeWindow || !PadCore.Support.Due(c.Settings.Opens, c.Settings.SupportAskedAt, DateTime.UtcNow))) return;
        if (support is null) { support = new SupportWindow { ShowActivated = now }; support.Closed += (_, _) => support = null; c.Settings = c.Settings with { SupportAskedAt = DateTime.UtcNow }; support.Show(); }
        if (now) support.Activate();
    }
    static void Open()
    {
        if (Updates.Blocked) { ShowRequired(true); return; }
        c.Settings = c.Settings with { Opens = PadCore.Support.Next(c.Settings.Opens, c.Settings.KeyTipShown) };
        var wait = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) }; wait.Tick += (_, _) => { wait.Stop(); AskSupport(false); }; wait.Start();
        if (window is null) { var w = new SettingsWindow(c, Updates); window = w; w.Closed += (_, _) => window = null; w.Show(); if (!c.Settings.KeyTipShown) w.ShowKeyTip(); }
        if (window.WindowState == WindowState.Minimized) window.WindowState = WindowState.Normal;
        window.Activate();
    }

    static void MakeTray(Application app)
    {
        using var ico = Application.GetResourceStream(new Uri("pack://application:,,,/PadDeck;component/Assets/PadDeck.ico")).Stream;
        tray = new Forms.NotifyIcon { Icon = new System.Drawing.Icon(ico, Forms.SystemInformation.SmallIconSize), Text = "PadDeck", Visible = true, ContextMenuStrip = new() };
        tray.MouseClick += (_, e) => { if (e.Button == Forms.MouseButtons.Left) Open(); };
        tray.ContextMenuStrip.Opening += (_, e) => { Fill(tray.ContextMenuStrip, app); e.Cancel = false; };
    }
    static void Fill(Forms.ContextMenuStrip m, Application app)
    {
        m.Items.Clear();
        m.RightToLeft = L.RightToLeft ? Forms.RightToLeft.Yes : Forms.RightToLeft.No;
        string state = Updates.Blocked ? T("Yangilash kerak", "Нужно обновить", "Update required") : !c.Settings.Enabled ? T("O‘chirilgan", "Выключено", "Off") : c.Input.Pad.Count == 0 ? T("Touchpad topilmadi", "Тачпад не найден", "No touchpad found") : T("Tayyor", "Готово", "Ready") + ": " + c.Settings.Trigger.Title();
        m.Items.Add(new Forms.ToolStripMenuItem(state) { Enabled = false });
        m.Items.Add(new Forms.ToolStripSeparator());
        m.Items.Add(new Forms.ToolStripMenuItem(T("Yoqilgan", "Включено", "Enabled"), null, (_, _) => c.Settings = c.Settings with { Enabled = !c.Settings.Enabled }) { Checked = c.Settings.Enabled });
        m.Items.Add(new Forms.ToolStripMenuItem(T("Sozlamalar…", "Настройки…", "Settings…"), null, (_, _) => Open()));
        if (Updates is { Step: UpdateStep.Available or UpdateStep.Failed, Next: { } r }) m.Items.Add(new Forms.ToolStripMenuItem(T("Yangilash: {0}", "Обновить до {0}", "Update to {0}", r.Version), null, (_, _) => { Open(); _ = Updates.Install(r); }));
        m.Items.Add(new Forms.ToolStripMenuItem(T("PadDeck’ni qo‘llab-quvvatlash", "Поддержать PadDeck", "Support PadDeck"), null, (_, _) => AskSupport(true)));
        m.Items.Add(new Forms.ToolStripSeparator());
        m.Items.Add(new Forms.ToolStripMenuItem(T("PadDeck’dan chiqish", "Выйти из PadDeck", "Quit PadDeck"), null, (_, _) => app.Shutdown()));
    }

    static void Log(object e)
    {
        try { Directory.CreateDirectory(Controller.Folder); File.AppendAllText(Path.Combine(Controller.Folder, "errors.log"), $"{DateTime.Now:s} {Version}\n{e}\n\n"); }
        catch (Exception x) when (x is IOException or UnauthorizedAccessException) { }
    }
}
