using System.Net.Sockets;
using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media.Imaging;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using PadDraw;
using static PadDraw.L;

namespace PadDeck;

sealed class App : Application
{
    public static string Version => Assembly.GetExecutingAssembly().GetName().Version!.ToString(3);
    static Stream LogoFile => Assembly.GetExecutingAssembly().GetManifestResourceStream("logo.png")!;
    public static readonly Lazy<Bitmap> LogoOnce = new(() => new(LogoFile));
    public static Bitmap Logo => LogoOnce.Value;
    static WindowIcon? icon;
    public static WindowIcon WindowLogo => icon ??= new(LogoFile);

    static string Door => Path.Combine(Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR") ?? "/tmp", "paddeck-app.sock");
    static string[] arguments = [];
    static Socket? door;
    static bool renewed;

    [STAThread]
    static int Main(string[] args)
    {
        arguments = args;
        if (args.Contains("--version")) { Console.WriteLine(Version); return 0; }
        // A second start only shows the window of the first.
        if (Knock(args.Contains("--quit") ? "quit" : "show") || args.Contains("--quit")) return 0;
        File.Delete(Door);
        door = new(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        door.Bind(new UnixDomainSocketEndPoint(Door)); door.Listen(4);
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Log(e.ExceptionObject);
        try { return AppBuilder.Configure<App>().UsePlatformDetect().StartWithClassicDesktopLifetime(args, l => l.ShutdownMode = ShutdownMode.OnExplicitShutdown); }
        finally { if (!renewed) File.Delete(Door); }
    }
    static bool Knock(string word)
    {
        try
        {
            using var s = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
            s.Connect(new UnixDomainSocketEndPoint(Door)); s.Send(System.Text.Encoding.ASCII.GetBytes(word)); return true;
        }
        catch (SocketException) { return false; }
    }

    Controller c = null!;
    IClassicDesktopStyleApplicationLifetime life = null!;
    Window? window;
    SupportWindow? support;
    TrayIcon? tray;

    public override void Initialize() { Styles.Add(new FluentTheme()); Ui.Install(this); }
    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime l) return;
        life = l;
        Dispatcher.UIThread.UnhandledException += (_, e) => { Log(e.Exception); e.Handled = true; };
        c = new Controller();
        c.Start();
        if (!c.Settings.AutostartApplied && Autostart.Installed) { Autostart.Enabled = true; c.Settings = c.Settings with { AutostartApplied = true }; }
        new Thread(Listen) { IsBackground = true }.Start();
        MakeTray();
        c.StatusChanged += FillTray;
        c.StatusChanged += Renew;
        DispatcherTimer.Run(() => { AskSupport(false); return true; }, TimeSpan.FromHours(1));
        if (c.Settings.Language is null) { window = new WelcomeWindow(c); window.Closed += (_, _) => { window = null; Open(); }; window.Show(); }
        else if (!arguments.Contains("--background")) Open();
        life.Exit += (_, _) => c.Stop();
        base.OnFrameworkInitializationCompleted();
    }
    void Listen()
    {
        while (true)
        {
            try
            {
                using var s = door!.Accept(); var b = new byte[8]; int n = s.Receive(b);
                Dispatcher.UIThread.Post(System.Text.Encoding.ASCII.GetString(b, 0, n) == "quit" ? () => life.Shutdown() : Open);
            }
            catch (SocketException) { Thread.Sleep(200); }
            catch (ObjectDisposedException) { return; }
        }
    }

    void Open()
    {
        c.Settings = c.Settings with { Opens = PadCore.Support.Next(c.Settings.Opens, c.Settings.KeyTipShown) };
        DispatcherTimer.RunOnce(() => AskSupport(false), TimeSpan.FromSeconds(2));
        if (window is null) { var w = new SettingsWindow(c); window = w; w.Closed += (_, _) => window = null; w.Show(); if (!c.Settings.KeyTipShown) w.ShowKeyTip(); }
        if (window.WindowState == WindowState.Minimized) window.WindowState = WindowState.Normal;
        window.Activate();
    }
    void AskSupport(bool now)
    {
        if (!now && (c.IsOpen || c.Settings.Language is null || !c.Settings.KeyTipShown || window is WelcomeWindow || !PadCore.Support.Due(c.Settings.Opens, c.Settings.SupportAskedAt, DateTime.UtcNow))) return;
        if (support is null) { support = new SupportWindow { ShowActivated = now }; support.Closed += (_, _) => support = null; c.Settings = c.Settings with { SupportAskedAt = DateTime.UtcNow }; support.Show(); }
        if (now) support.Activate();
    }

    static readonly (DateTime, long) started = Stamp();
    static (DateTime, long) Stamp() { var f = new FileInfo(Path.Combine(AppContext.BaseDirectory, "paddeck.dll")); return f.Exists ? (f.LastWriteTimeUtc, f.Length) : default; }
    /// <summary>After an update the files on disk are no longer those of this program: it starts the new one and leaves. The service restarts then, so that is when to look.</summary>
    void Renew()
    {
        if (!Autostart.Installed || !c.Link.Connected || c.IsOpen || Stamp() is var s && (s == started || s == default)) return;
        c.StatusChanged -= Renew;
        renewed = true; door?.Dispose(); File.Delete(Door);
        Shell.Start(Environment.ProcessPath!, window is null ? ["--background"] : []);
        life.Shutdown();
    }

    void MakeTray()
    {
        tray = new TrayIcon { Icon = WindowLogo, ToolTipText = "PadDeck", IsVisible = true };
        tray.Clicked += (_, _) => Open();
        TrayIcon.SetIcons(this, [tray]);
        FillTray();
    }
    public static string Status(Controller c) => !c.Link.Connected ? T("Xizmat ishlamayapti", "Служба не работает", "The service is not running") : c.Link.Pads == 0 ? T("Touchpad topilmadi", "Тачпад не найден", "No touchpad found")
        : c.Settings.Enabled && c.Link.Taken <= 0 ? T("Klaviatura ulanmadi", "Клавиатура не подключена", "The keyboard is not connected") : T("Ulangan", "Подключён", "Connected");
    void FillTray()
    {
        if (tray is null) return;
        NativeMenuItem Item(string s, Action f) { var i = new NativeMenuItem(s); i.Click += (_, _) => f(); return i; }
        var on = Item(T("Yoqilgan", "Включено", "Enabled"), () => c.Settings = c.Settings with { Enabled = !c.Settings.Enabled });
        on.ToggleType = MenuItemToggleType.CheckBox; on.IsChecked = c.Settings.Enabled;
        tray.Menu = [new NativeMenuItem(c.Settings.Enabled ? Status(c) : T("O‘chirilgan", "Выключено", "Off")) { IsEnabled = false }, new NativeMenuItemSeparator(), on,
            Item(T("Sozlamalar…", "Настройки…", "Settings…"), Open), Item(T("PadDeck’ni qo‘llab-quvvatlash", "Поддержать PadDeck", "Support PadDeck"), () => AskSupport(true)),
            new NativeMenuItemSeparator(), Item(T("PadDeck’dan chiqish", "Выйти из PadDeck", "Quit PadDeck"), () => life.Shutdown())];
    }

    static void Log(object e)
    {
        try { Directory.CreateDirectory(Controller.Folder); File.AppendAllText(Path.Combine(Controller.Folder, "errors.log"), $"{DateTime.Now:s} {Version}\n{e}\n\n"); }
        catch (Exception x) when (x is IOException or UnauthorizedAccessException) { }
    }
}
