using System.Diagnostics;
using System.IO;
using System.Windows.Threading;
using Microsoft.Win32;
using PadCore;
using PadDraw;
using static PadDraw.L;

namespace PadDeck;

/// <summary>Joins the input thread, the system and the panel. Lives on the UI thread.</summary>
sealed class Controller
{
    public static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PadDeck");
    public static string File => Path.Combine(Folder, "settings.json");

    readonly Dispatcher ui = Dispatcher.CurrentDispatcher;
    readonly LevelWriter writer = new();
    readonly DispatcherTimer frame, later, upkeep;
    readonly Stopwatch clock = Stopwatch.StartNew();
    public readonly InputThread Input = new();
    public readonly HudWindow Hud = new();
    /// <summary>The self-test must not touch the user's settings.</summary>
    public bool Persists = true;
    /// <summary>In the self-test actions are only recorded.</summary>
    public Action<PadAction>? DryRun;
    public Action<int>? SeekSink;

    Settings settings = new();
    /// <summary>A required update is waiting: the key does nothing.</summary>
    public bool Blocked { get; set { if (field == value) return; field = value; Apply(); } }
    PadState state = new();
    double level, padAspect, contentAt, fadeFrom = -1, lastDraw;
    bool levelOK, dirty, hidden;
    double? brightness;

    public event Action? Changed, StatusChanged;
    public event Action<List<Touch>>? Fingers;
    public bool IsOpen { get; private set; }
    public PadState State => state;
    public double LastOpenMs { get; private set; }
    public double WorstFrameMs { get; set; }

    public Settings Settings
    {
        get => settings;
        set
        {
            settings = value;
            Apply();
            if (Persists) { try { value.Save(File); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } }
            Changed?.Invoke();
        }
    }

    public Controller()
    {
        frame = new(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(15) };
        frame.Tick += (_, _) => Tick();
        later = new(DispatcherPriority.Normal);
        later.Tick += (_, _) => { later.Stop(); if (!IsOpen) FadeOut(); };
        upkeep = new(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(60) };
        upkeep.Tick += (_, _) => Input.Refresh();
    }

    public void Start(Settings s)
    {
        settings = s;
        // Normal priority keeps the order; the input thread itself never waits for the UI.
        Input.Opened += () => ui.BeginInvoke(DispatcherPriority.Send, Open);
        Input.Closed += () => ui.BeginInvoke(DispatcherPriority.Send, Close);
        Input.Events += e => ui.BeginInvoke(DispatcherPriority.Send, () => { foreach (var x in e) Handle(x); });
        Input.Fingers += (t, _) => { if (Fingers != null) ui.BeginInvoke(DispatcherPriority.Input, () => Fingers?.Invoke(t)); };
        Input.AspectChanged += a => ui.BeginInvoke(() => padAspect = a);
        Input.Start();
        Apply();
        SystemEvents.SessionSwitch += OnSession;
        SystemEvents.PowerModeChanged += OnPower;
        SystemEvents.DisplaySettingsChanged += OnDisplay;
        upkeep.Start();
        ReadBrightness();
        // The first drawing compiles code and loads fonts: do it before the user is waiting.
        ui.BeginInvoke(DispatcherPriority.ApplicationIdle, () => { if (!IsOpen) { Hud.Place(); using var o = SkiaSharp.SKSurface.Create(new SkiaSharp.SKImageInfo(700, 440)); PadPainter.Draw(o.Canvas, new(0, 0, 600, 369), state); } });
    }

    public void Stop()
    {
        SystemEvents.SessionSwitch -= OnSession; SystemEvents.PowerModeChanged -= OnPower; SystemEvents.DisplaySettingsChanged -= OnDisplay;
        Input.Stop();
        for (int i = 0; i < 50 && writer.Busy; i++) Thread.Sleep(10);
        Hud.Dispose();
    }

    void OnSession(object s, SessionSwitchEventArgs e) => Input.Release();
    void OnPower(object s, PowerModeChangedEventArgs e) { Input.Release(); if (e.Mode == PowerModes.Resume) { Input.Refresh(); Input.Rescan(); ReadBrightness(); } }
    void OnDisplay(object? s, EventArgs e) { Brightness.Forget(); ReadBrightness(); }

    void Apply()
    {
        L.Current = settings.Language ?? L.Preferred();
        var layout = settings.Layout;
        Input.Configure(settings.Trigger.Vk(), settings.Enabled && !Blocked, layout, settings.AbsoluteLevels, settings.Sensitivity, settings.Buttons.Length);
        state = Decorate(state with { Layout = layout });
        dirty = true;
        StatusChanged?.Invoke();
    }

    /// <summary>Colours, words and button faces from the current settings.</summary>
    public PadState Decorate(PadState s) => s with
    {
        Style = settings.Style, Color = settings.Color, Buttons = [.. settings.Buttons.Select(a => new ButtonFace(a.Icon, a.ShortTitle, AppIcons.For(a)))],
        DrawHint = T("Shakl chizing", "Нарисуйте фигуру", "Draw a shape"), VolumeText = Zone.Volume.Title(), BrightnessText = Zone.Brightness.Title(),
        ForwardText = T("Oldinga", "Вперёд", "Forward"), BackText = T("Orqaga", "Назад", "Back"),
    };

    // ── Panel ──────────────────────────────────────────────

    void Open()
    {
        if (IsOpen) return;
        var t = clock.Elapsed.TotalMilliseconds;
        IsOpen = true; hidden = false; fadeFrom = -1; later.Stop();
        state = Decorate(state) with { Active = null, Finger = null, Stroke = [], Highlight = -1, Content = Content.None, Volume = Volume.Heard(), Brightness = brightness };
        ReadBrightness();
        if (settings.ShowPanel) { Hud.Place(); Draw(); }
        frame.Start();
        LastOpenMs = clock.Elapsed.TotalMilliseconds - t;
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

    public const double FadeTime = 0.13;
    /// <summary>The panel closes the moment the key is let go; only a result that has just appeared stays long enough to read.</summary>
    public static double Linger(Content c, double age) => c.Kind != ContentKind.Message ? 0 : Math.Max(0, (c.Ok ? 0.45 : 1.2) - Math.Max(0, age));

    void FadeOut() { if (!Hud.Visible) { frame.Stop(); return; } fadeFrom = clock.Elapsed.TotalSeconds; frame.Start(); }

    void Tick()
    {
        double now = clock.Elapsed.TotalSeconds;
        if (fadeFrom >= 0)
        {
            double k = 1 - (now - fadeFrom) / FadeTime;
            if (k <= 0) { Hud.Hide(); fadeFrom = -1; frame.Stop(); } else Hud.Fade(k);
            return;
        }
        if (hidden || !settings.ShowPanel) { if (!IsOpen) frame.Stop(); return; }
        // Moving water and lights at 30 frames a second, everything else only when something changed.
        bool moving = settings.Style is PadStyle.Tomchi or PadStyle.Rgb or PadStyle.Terminal;
        if (dirty || moving && now - lastDraw > 0.031) Draw();
    }

    void Draw()
    {
        double t = clock.Elapsed.TotalMilliseconds;
        dirty = false;
        lastDraw = t / 1000;
        Hud.Draw(state with { Time = lastDraw }, 1);
        WorstFrameMs = Math.Max(WorstFrameMs, clock.Elapsed.TotalMilliseconds - t);
    }

    void Set(PadState s) { if (s.Content != state.Content) contentAt = clock.Elapsed.TotalSeconds; state = s; dirty = true; }

    // ── Events ─────────────────────────────────────────────

    public void Handle(PadEvent e)
    {
        // Late events must not start anything after the key was released.
        if (!IsOpen) return;
        switch (e.Kind)
        {
            case EventKind.Began:
                Set(state with { Active = e.Zone, Stroke = [], Highlight = -1, Content = Content.None });
                if (e.Zone is Zone.Volume or Zone.Brightness)
                {
                    double? v = e.Zone == Zone.Volume ? Volume.Heard() : brightness;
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
                if (SeekSink != null) SeekSink(e.Index);
                else if (settings.Seek == SeekMode.Arrows) Keys.Press(e.Index > 0 ? Keys.Right : Keys.Left);
                else Keys.Press(e.Index > 0 ? Keys.NextTrack : Keys.PrevTrack);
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
        writer.Write(z, n);
        if (z == Zone.Brightness) brightness = n;
        Set(state with { Volume = z == Zone.Volume ? n : state.Volume, Brightness = z == Zone.Brightness ? n : state.Brightness, Content = new(ContentKind.Level, z, n) });
    }

    /// <summary>Asking the screen takes a moment, so it is done in the background and the last known value is shown meanwhile.</summary>
    void ReadBrightness() => Task.Run(Brightness.Get).ContinueWith(t => ui.BeginInvoke(() =>
    {
        if (t.IsFaulted || state.Active == Zone.Brightness || writer.Busy) return;
        brightness = t.Result;
        if (state.Brightness != brightness) Set(state with { Brightness = brightness });
    }), TaskScheduler.Default);

    async void Perform(PadAction a, PadShape? shape)
    {
        if (DryRun is null && Actions.HidesPanel(a.Kind) && Hud.Visible)
        {
            hidden = true;
            Hud.Hide();
            await Task.Delay(60); // let the desktop repaint without the panel
        }
        string? error = null;
        if (DryRun != null) DryRun(a); else error = Actions.Run(a, Hud.Handle);
        string prefix = shape?.Title() ?? "";
        if (error != null) { if (hidden) { hidden = false; } Set(state with { Content = Error(shape is null ? error : $"{prefix}: {error}") }); return; }
        var (text, icon) = (a.Title, a.Icon);
        if (a.Kind == ActionKind.Mute && DryRun is null && Volume.Muted is { } m)
        {
            (text, icon) = m ? (T("Ovoz o‘chdi", "Звук выключен", "Muted"), "vol0") : (T("Ovoz yondi", "Звук включён", "Unmuted"), "vol3");
            state = state with { Volume = Volume.Heard() };
        }
        if (shape is { } s) { text = $"{prefix} → {text}"; icon = s.ToString(); }
        Set(state with { Content = new(ContentKind.Message, Icon: icon, Text: text) });
    }
}
