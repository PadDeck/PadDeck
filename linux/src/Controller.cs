using System.Diagnostics;
using Avalonia.Threading;
using PadCore;
using PadDraw;
using static PadDraw.L;

namespace PadDeck;

/// <summary>Joins the input service, the desktop and the panel. Lives on the UI thread.</summary>
sealed class Controller
{
    public static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PadDeck");
    static string SettingsFile => Path.Combine(Folder, "settings.json");

    readonly LevelWriter writer = new();
    readonly DispatcherTimer frame, later;
    readonly Stopwatch clock = Stopwatch.StartNew();
    public readonly Link Link = new();
    public readonly Panel Panel = new();

    Settings settings = Settings.Load(SettingsFile);
    PadState state = new();
    double level, contentAt, fadeFrom = -1, lastDraw;
    bool levelOK, dirty, hidden;
    double? volume, brightness;

    public event Action? StatusChanged;
    public event Action<List<Touch>>? Fingers;
    public bool IsOpen { get; private set; }
    public PadState State => state;

    public Settings Settings
    {
        get => settings;
        set
        {
            settings = value;
            Apply();
            try { value.Save(SettingsFile); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
    }

    public Controller()
    {
        frame = new(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(15) };
        frame.Tick += (_, _) => Tick();
        later = new();
        later.Tick += (_, _) => { later.Stop(); if (!IsOpen) FadeOut(); };
    }

    static void Ui(Action a) => Dispatcher.UIThread.Post(a, DispatcherPriority.Send);
    public void Start()
    {
        Link.Opened += () => Ui(Open);
        Link.Closed += () => Ui(Close);
        Link.Events += e => Ui(() => { foreach (var x in e) Handle(x); });
        Link.Fingers += t => { if (Fingers != null) Ui(() => Fingers?.Invoke(t)); };
        Link.StatusChanged += () => Ui(() => StatusChanged?.Invoke());
        Apply();
        Link.Start();
        ReadLevels();
        // The first drawing compiles code and loads fonts: do it before the user is waiting.
        Dispatcher.UIThread.Post(() => { if (!IsOpen) { Panel.Place(); using var o = SkiaSharp.SKSurface.Create(new SkiaSharp.SKImageInfo(700, 440)); PadPainter.Draw(o.Canvas, new(0, 0, 600, 369), state); } }, DispatcherPriority.Background);
    }
    public void Stop() { Link.Stop(); for (int i = 0; i < 50 && writer.Busy; i++) Thread.Sleep(10); Panel.Dispose(); }

    void Apply()
    {
        L.Current = settings.Language ?? L.Preferred(Language());
        var layout = settings.Layout;
        Link.Configure(settings.Trigger, settings.Enabled, layout, settings.AbsoluteLevels, settings.Sensitivity, settings.Buttons.Length);
        state = Decorate(state with { Layout = layout });
        dirty = true;
        StatusChanged?.Invoke();
    }
    /// <summary>uz_UZ.UTF-8 -> uz-UZ</summary>
    static string Language() => (new[] { "LC_ALL", "LC_MESSAGES", "LANG" }.Select(Environment.GetEnvironmentVariable).FirstOrDefault(x => !string.IsNullOrEmpty(x)) ?? "en").Split('.', '@')[0].Replace('_', '-');

    /// <summary>Colours, words and button faces from the current settings.</summary>
    public PadState Decorate(PadState s) => s with
    {
        Style = settings.Style, Color = settings.Color, Buttons = [.. settings.Buttons.Select(a => new ButtonFace(a.Icon, a.ShortTitle, Apps.Icon(a)))],
        DrawHint = T("Shakl chizing", "Нарисуйте фигуру", "Draw a shape"), VolumeText = Zone.Volume.Title(), BrightnessText = Zone.Brightness.Title(),
        ForwardText = T("Oldinga", "Вперёд", "Forward"), BackText = T("Orqaga", "Назад", "Back"),
    };

    // ── Panel ──────────────────────────────────────────────

    void Open()
    {
        if (IsOpen) return;
        IsOpen = true; hidden = false; fadeFrom = -1; later.Stop();
        state = Decorate(state) with { Active = null, Finger = null, Stroke = [], Highlight = -1, Content = Content.None, Volume = volume, Brightness = brightness };
        ReadLevels();
        if (settings.ShowPanel) { Panel.Place(); Draw(); }
        frame.Start();
    }

    void Close()
    {
        if (!IsOpen) return;
        IsOpen = false;
        state = state with { Active = null, Finger = null, Stroke = [], Highlight = -1 };
        dirty = true;
        double wait = Linger(state.Content, clock.Elapsed.TotalSeconds - contentAt);
        if (wait > 0) { later.Interval = TimeSpan.FromSeconds(wait); later.Start(); } else FadeOut();
    }

    const double FadeTime = 0.13;
    /// <summary>The panel closes the moment the key is let go; only a result that has just appeared stays long enough to read.</summary>
    static double Linger(Content c, double age) => c.Kind != ContentKind.Message ? 0 : Math.Max(0, (c.Ok ? 0.45 : 1.2) - Math.Max(0, age));
    void FadeOut() { if (!Panel.Visible) { frame.Stop(); return; } fadeFrom = clock.Elapsed.TotalSeconds; frame.Start(); }

    void Tick()
    {
        double now = clock.Elapsed.TotalSeconds;
        if (fadeFrom >= 0)
        {
            double k = 1 - (now - fadeFrom) / FadeTime;
            if (k <= 0) { Panel.Hide(); fadeFrom = -1; frame.Stop(); } else Panel.Fade(k);
            return;
        }
        if (hidden || !settings.ShowPanel) { if (!IsOpen) frame.Stop(); return; }
        bool moving = settings.Style is PadStyle.Tomchi or PadStyle.Rgb or PadStyle.Terminal;
        if (dirty || moving && now - lastDraw > 0.031) Draw();
    }
    void Draw() { dirty = false; lastDraw = clock.Elapsed.TotalSeconds; Panel.Draw(state with { Time = lastDraw }, 1); }
    void Set(PadState s) { if (s.Content != state.Content) contentAt = clock.Elapsed.TotalSeconds; state = s; dirty = true; }

    // ── Events ─────────────────────────────────────────────

    void Handle(PadEvent e)
    {
        // Late events must not start anything after the key was released.
        if (!IsOpen) return;
        switch (e.Kind)
        {
            case EventKind.Began:
                Set(state with { Active = e.Zone, Stroke = [], Highlight = -1, Content = Content.None });
                if (e.Zone is Zone.Volume or Zone.Brightness)
                {
                    double? v = e.Zone == Zone.Volume ? volume : brightness;
                    levelOK = v != null;
                    level = v ?? 0;
                    Set(state with
                    {
                        Content = levelOK ? new(ContentKind.Level, e.Zone, level) : Error(e.Zone == Zone.Volume
                            ? T("Bu qurilmada ovoz boshqarilmaydi", "Громкость этого устройства не регулируется", "This device has no volume control")
                            : T("Bu ekran yorqinligi boshqarilmaydi", "Яркость этого экрана не регулируется", "This screen’s brightness can’t be changed")),
                    });
                }
                break;
            case EventKind.Finger: Set(state with { Finger = e.Pos }); break;
            case EventKind.LevelDelta: SetLevel(e.Zone, level + e.Value); break;
            case EventKind.LevelSet: SetLevel(e.Zone, e.Value); break;
            case EventKind.Seek:
                Set(state with { Content = new(ContentKind.Seek, Index: e.Index) });
                Link.Send("press " + (settings.Seek == SeekMode.Arrows ? e.Index > 0 ? "right" : "left" : e.Index > 0 ? "next" : "prev"));
                break;
            case EventKind.Highlight: Set(state with { Highlight = e.Index, Content = new(ContentKind.Buttons, Index: e.Index) }); break;
            case EventKind.Trigger: if (e.Index >= 0 && e.Index < settings.Buttons.Length) Perform(settings.Buttons[e.Index], null); break;
            case EventKind.Stroke: Set(state with { Stroke = e.Stroke! }); break;
            case EventKind.Shape:
                if (e.Shape is { } s) Perform(settings.Shape(s), s);
                else Set(state with { Content = new(ContentKind.Message, Icon: "question", Text: T("Shakl tanilmadi", "Фигура не распознана", "Shape not recognised"), Ok: false) });
                break;
            case EventKind.Ended:
                Set(state with { Active = null, Finger = null, Stroke = [], Highlight = -1, Content = state.Content.Kind == ContentKind.Buttons ? Content.None : state.Content });
                break;
        }
    }

    static Content Error(string text) => new(ContentKind.Message, Icon: "warn", Text: text, Ok: false);

    void SetLevel(Zone z, double v)
    {
        if (!levelOK) return;
        // A completely black screen would look like a fault.
        double n = Math.Clamp(v, z == Zone.Brightness ? 0.01 : 0, 1);
        if (n == level) return;
        level = n;
        if (z == Zone.Volume) { volume = n; writer.Write(n); } else { brightness = n; Link.Send($"bright {(int)Math.Round(n * 1000)}"); }
        Set(state with { Volume = volume, Brightness = brightness, Content = new(ContentKind.Level, z, n) });
    }

    /// <summary>Asking takes a few milliseconds, so it is done in the background and the last known value is shown meanwhile.</summary>
    void ReadLevels() => Task.Run(() => (Volume.Heard(), Brightness.Get())).ContinueWith(t => Ui(() =>
    {
        if (t.IsFaulted) return;
        if (state.Active != Zone.Volume && !writer.Busy) volume = t.Result.Item1;
        if (state.Active != Zone.Brightness) brightness = t.Result.Item2;
        if (state.Volume != volume || state.Brightness != brightness) Set(state with { Volume = volume, Brightness = brightness });
    }), TaskScheduler.Default);

    async void Perform(PadAction a, PadShape? shape)
    {
        if (Actions.HidesPanel(a.Kind) && Panel.Visible)
        {
            hidden = true;
            Panel.Hide();
            await Task.Delay(80); // let the desktop repaint without the panel
        }
        string prefix = shape?.Title() ?? "";
        var error = await Task.Run(() => Actions.Run(a, Link));
        if (error != null) { hidden = false; Set(state with { Content = Error(shape is null ? error : $"{prefix}: {error}") }); return; }
        var (text, icon) = (a.Title, a.Icon);
        if (a.Kind == ActionKind.Mute && await Task.Run(() => Volume.Muted) is { } m)
        {
            (text, icon) = m ? (T("Ovoz o‘chdi", "Звук выключен", "Muted"), "vol0") : (T("Ovoz yondi", "Звук включён", "Unmuted"), "vol3");
            ReadLevels();
        }
        if (shape is { } s) { text = $"{prefix} → {text}"; icon = s.ToString(); }
        Set(state with { Content = new(ContentKind.Message, Icon: icon, Text: text) });
    }
}
