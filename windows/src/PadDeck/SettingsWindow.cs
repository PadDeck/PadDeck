using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using PadCore;
using PadDraw;
using static PadDraw.L;
using static PadDeck.Ui;

namespace PadDeck;

enum Page { General, Design, Zones, Buttons, Shapes, Support }

sealed class SettingsWindow : Window
{
    readonly Controller c;
    readonly Border body = new();
    readonly StackPanel nav = new() { Margin = new(8, 8, 4, 8) };
    ScrollViewer? scroll;
    Image? live;
    TextBlock? padStatus;
    List<Touch> fingers = [];
    readonly DispatcherTimer redraw;
    readonly Updater updater;
    readonly System.Windows.Controls.Primitives.Popup about = new() { StaysOpen = false, AllowsTransparency = true, Placement = System.Windows.Controls.Primitives.PlacementMode.Right, HorizontalOffset = 6 };
    TextBlock? versionLine;
    bool liveDirty;
    public Page Page { get; private set; } = Page.General;

    public SettingsWindow(Controller controller, Updater up)
    {
        c = controller; updater = up;
        Title = "PadDeck"; Width = 960; Height = 700; MinWidth = 780; MinHeight = 480;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Icon = App.Logo;
        redraw = new(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(33) };
        redraw.Tick += (_, _) => { if (liveDirty) DrawLive(); };
        c.Fingers += OnFingers;
        c.StatusChanged += OnStatus;
        updater.Changed += OnUpdate;
        Closed += (_, _) => { updater.Changed -= OnUpdate; about.IsOpen = false; c.Fingers -= OnFingers; c.StatusChanged -= OnStatus; redraw.Stop(); };
        Build();
        redraw.Start();
    }

    void OnFingers(List<Touch> t) { fingers = t; liveDirty = true; }
    void OnStatus() => Dispatcher.BeginInvoke(DispatcherPriority.Background, UpdateStatus);

    void OnUpdate() { UpdateVersion(); if (about.IsOpen) FillAbout(); }
    void UpdateVersion()
    {
        if (versionLine is null) return;
        bool on = updater.Next != null;
        versionLine.Text = on ? T("Yangi versiya: {0}", "Новая версия: {0}", "New version: {0}", updater.Next!.Version) : App.Version;
        versionLine.SetResourceReference(TextBlock.ForegroundProperty, on ? "AccentTextFillColorPrimaryBrush" : "TextFillColorSecondaryBrush");
    }
    /// <summary>What a click on the logo opens: the version and the check for a new one.</summary>
    internal void ShowAbout(UIElement at) { about.PlacementTarget = at; FillAbout(); about.IsOpen = true; }
    internal FrameworkElement AboutCard => (FrameworkElement)about.Child;
    void FillAbout()
    {
        var card = new Border { Child = UpdateParts.About(updater), CornerRadius = new(10), BorderThickness = new(1), Padding = new(22, 20, 22, 18), Margin = new(4), Width = 280, FlowDirection = FlowDirection };
        about.Child = card.Res(Border.BackgroundProperty, "SolidBackgroundFillColorBaseBrush").Res(Border.BorderBrushProperty, "ControlStrongStrokeColorDefaultBrush");
    }
    internal Button Logo = null!;

    /// <summary>Everything is made again: a language change alters every word.</summary>
    void Build()
    {
        FlowDirection = L.RightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        var g = new Grid();
        g.ColumnDefinitions.Add(new() { Width = new(230) }); g.ColumnDefinitions.Add(new());
        if (nav.Parent is Panel a) a.Children.Clear();
        if (body.Parent is Panel b) b.Children.Clear();
        g.Children.Add(nav);
        Grid.SetColumn(body, 1); g.Children.Add(body);
        Content = g; root = g; tip = null;
        Show(Page);
        if (tipOn) ShowKeyTip();
    }

    static string PageName(Page p) => p switch
    {
        Page.General => T("Umumiy", "Основные", "General"), Page.Design => T("Dizayn", "Дизайн", "Design"), Page.Zones => T("Zonalar", "Зоны", "Zones"),
        Page.Buttons => T("Tugmalar", "Кнопки", "Buttons"), Page.Shapes => T("Shakllar", "Фигуры", "Shapes"),
        _ => T("Qo‘llab-quvvatlash", "Поддержать", "Support"),
    };

    public void Show(Page p, bool keepScroll = false)
    {
        double at = keepScroll ? scroll?.VerticalOffset ?? 0 : 0;
        Page = p; live = null; padStatus = null;
        nav.Children.Clear();
        var head = new StackPanel { Orientation = Orientation.Horizontal, Margin = new(4, 2, 0, 2) };
        head.Children.Add(new Image { Source = App.Logo, Width = 36, Height = 36, Margin = new(0, 0, 12, 0) });
        var hs = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        hs.Children.Add(Text("PadDeck", 16, bold: true)); hs.Children.Add(versionLine = Text(App.Version, 12, soft: true));
        head.Children.Add(hs);
        Logo = Tile(head, false, "PadDeck " + App.Version, () => ShowAbout(Logo)).With(b => { b.Background = Brushes.Transparent; b.Margin = new(0, 0, 0, 10); });
        nav.Children.Add(Logo);
        UpdateVersion();
        foreach (var q in Enum.GetValues<Page>())
        {
            var s = new StackPanel { Orientation = Orientation.Horizontal, Margin = new(6, 2, 0, 2) };
            s.Children.Add(Ui.Icon(q switch { Page.General => "quick", Page.Design => "moon", Page.Zones => "taskview", Page.Buttons => "app", Page.Shapes => "Triangle", _ => "heart" }, 18));
            s.Children.Add(Text(PageName(q)).With(t => t.Margin = new(12, 0, 0, 0)));
            var b = Tile(s, false, PageName(q), () => Show(q));
            if (q == p) b.Res(BackgroundProperty, "SubtleFillColorSecondaryBrush"); else b.Background = Brushes.Transparent;
            nav.Children.Add(b);
        }
        var page = new StackPanel { Margin = new(24, 16, 28, 28), MaxWidth = 860 };
        page.Children.Add(Text(PageName(p), 28, bold: true).With(t => t.Margin = new(0, 0, 0, 16)));
        foreach (var e in p switch { Page.General => General(), Page.Design => Design(), Page.Zones => Zones(), Page.Buttons => Buttons(), Page.Shapes => Shapes(), _ => [Card(SupportParts.Body(false, () => { }).With(b => { b.MaxWidth = 400; b.Margin = new(0, 18, 0, 18); }))] }) page.Children.Add(e);
        scroll = new ScrollViewer { Content = page, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false };
        body.Child = scroll;
        if (at > 0) { scroll.UpdateLayout(); scroll.ScrollToVerticalOffset(at); }
        UpdateStatus();
    }

    // ── The key hint ───────────────────────────────────────
    Grid root = null!;
    Grid? tip;
    bool tipOn;
    FrameworkElement? keyRow;
    internal Grid? Tip => tip;
    internal FrameworkElement KeyRow => keyRow!;

    /// <summary>Once, on the first look at the settings: everything is grey except the row where the key is chosen.</summary>
    internal void ShowKeyTip()
    {
        tipOn = true;
        if (Page != Page.General) Show(Page.General);
        var dim = new System.Windows.Shapes.Path { Fill = new SolidColorBrush(Color.FromArgb(190, 56, 56, 56)) };
        var ring = new System.Windows.Shapes.Rectangle { Stroke = Brushes.White, StrokeThickness = 2, RadiusX = 7, RadiusY = 7, IsHitTestVisible = false, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
        var text = Text(T("Panel qaysi tugmani bosib turganda chiqishini shu yerdan o‘zingiz tanlaysiz", "Здесь можно выбрать, какую клавишу удерживать, чтобы появлялась панель", "Choose here which key to hold to open the panel"), 15, bold: true).With(t => { t.TextAlignment = TextAlignment.Center; t.Foreground = Brushes.Black; });
        var ok = new Button { Content = T("Tushunarli", "Понятно", "Got it"), HorizontalAlignment = HorizontalAlignment.Center, MinWidth = 120, Height = 34, Margin = new(0, 12, 0, 0), IsDefault = true };
        ok.SetResourceReference(StyleProperty, "AccentButtonStyle");
        ok.Click += (_, _) => EndKeyTip();
        var p = new StackPanel(); p.Children.Add(text); p.Children.Add(ok);
        var card = new Border { Child = p, Background = Brushes.White, CornerRadius = new(10), Padding = new(18, 16, 18, 16), Width = 340, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
        var arrow = new System.Windows.Shapes.Polygon { Points = [new(0, 10), new(10, 0), new(20, 10)], Fill = Brushes.White, IsHitTestVisible = false, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
        // Left to right inside, whatever the language: the numbers below are measured from the left.
        if (tip != null) root.Children.Remove(tip);
        var layer = tip = new Grid { FlowDirection = FlowDirection.LeftToRight };
        foreach (var x in new UIElement[] { dim, ring, card, arrow }) layer.Children.Add(x);
        text.FlowDirection = FlowDirection;
        Grid.SetColumnSpan(layer, 2);
        root.Children.Add(layer);
        Rect was = default; Size full = default;
        void Place()
        {
            if (tip != layer || keyRow is not { IsLoaded: true } k || layer.ActualWidth == 0) return;
            var r = k.TransformToVisual(layer).TransformBounds(new Rect(k.RenderSize)); r.Inflate(3, 3);
            if (r == was && full == layer.RenderSize) return;
            was = r; full = layer.RenderSize;
            // The hole is not part of the shape, so clicks there reach the list of keys.
            dim.Data = new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(new Rect(full)), new RectangleGeometry(r, 7, 7));
            ring.Width = r.Width; ring.Height = r.Height; ring.Margin = new(r.X, r.Y, 0, 0);
            card.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            bool above = r.Y - 16 - card.DesiredSize.Height > 0;
            double x = r.X + r.Width / 2;
            card.Margin = new(x - 170, above ? r.Y - 16 - card.DesiredSize.Height : r.Bottom + 16, 0, 0);
            arrow.Margin = new(x - 10, above ? r.Y - 17 : r.Bottom + 7, 0, 0);
            arrow.LayoutTransform = Transform.Identity; arrow.RenderTransformOrigin = new(0.5, 0.5); arrow.RenderTransform = new ScaleTransform(1, above ? -1 : 1);
        }
        LayoutUpdated += OnLayout;
        void OnLayout(object? s, EventArgs e) { if (tip != layer) LayoutUpdated -= OnLayout; else Place(); }
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => { keyRow?.BringIntoView(); ok.Focus(); });
    }
    void EndKeyTip()
    {
        if (!tipOn) return;
        tipOn = false;
        if (tip != null) root.Children.Remove(tip);
        tip = null;
        c.Settings = c.Settings with { KeyTipShown = true };
    }

    void Set(Func<Settings, Settings> f, bool rebuild = false) { c.Settings = f(c.Settings); if (rebuild) Show(Page, true); else liveDirty = true; }

    // ── General ────────────────────────────────────────────
    IEnumerable<UIElement> General()
    {
        var s = c.Settings;
        var g = new Grid();
        g.ColumnDefinitions.Add(new() { Width = GridLength.Auto }); g.ColumnDefinitions.Add(new());
        live = new Image { Width = 330, FlowDirection = FlowDirection.LeftToRight };
        RenderOptions.SetBitmapScalingMode(live, BitmapScalingMode.HighQuality);
        g.Children.Add(live);
        var t = new StackPanel { Margin = new(20, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        t.Children.Add(Text(T("{0} tugmasini bosib turing — touchpad boshqaruv paneliga aylanadi. Qo‘yib yuborsangiz, yana oddiy touchpad.",
            "Удерживайте {0} — тачпад станет панелью управления. Отпустите — снова обычный тачпад.", "Hold {0} and the touchpad becomes a control panel. Let go and it’s a normal touchpad again.", s.Trigger.Title()), 15));
        t.Children.Add(Text(T("Bekor qilish: Esc.", "Отмена: Esc.", "To cancel, press Esc."), 12, soft: true, top: 8));
        Grid.SetColumn(t, 1); g.Children.Add(t);
        yield return Card(g);
        DrawLive();

        string lang = T("Til", "Язык", "Language");
        yield return Row("globe", lang, null, Choice(Enum.GetValues<Lang>().Select(l => (l, L.Title(l))), L.Current, lang, l => Dispatcher.BeginInvoke(() => { c.Settings = c.Settings with { Language = l }; Build(); })));
        string on = T("PadDeck yoqilgan", "PadDeck включён", "PadDeck enabled");
        yield return Row("check", on, null, Toggle(s.Enabled, on, v => Set(x => x with { Enabled = v })));
        string key = T("Bosib turiladigan tugma", "Клавиша удержания", "Key to hold");
        yield return keyRow = Row("app", key, s.Trigger switch
        {
            TriggerKey.RightAlt => T("AltGr bilan yoziladigan harflar ishlatilsa, boshqa tugmani tanlang.", "Если вы набираете символы через AltGr, выберите другую клавишу.", "If you type characters with AltGr, choose another key."),
            TriggerKey.CapsLock => T("Bir marta tez bosilsa, Caps Lock odatdagidek ishlaydi.", "Быстрое нажатие работает как обычный Caps Lock.", "A quick tap still works as Caps Lock."),
            _ => T("Boshqa tugmalar bilan birga bosilganda (masalan, Ctrl+C) odatdagidek ishlaydi.", "Сочетания вроде Ctrl+C работают как обычно.", "Shortcuts such as Ctrl+C keep working as usual."),
        }, Choice(Enum.GetValues<TriggerKey>().Select(k => (k, k.Title())), s.Trigger, key, k => Dispatcher.BeginInvoke(() => { Set(x => x with { Trigger = k }, true); EndKeyTip(); })));
        string show = T("Ekranda panelni ko‘rsatish", "Показывать панель на экране", "Show the panel on screen");
        yield return Row("desktop", show, null, Toggle(s.ShowPanel, show, v => Set(x => x with { ShowPanel = v })));
        string login = T("Windows bilan birga ochilsin", "Запускать вместе с Windows", "Start with Windows");
        yield return Row("quick", login, null, Toggle(Autostart.Enabled, login, v => { if (c.Persists) Autostart.Enabled = v; }));

        if (updater.Official)
        {
            string auto = T("Avtomatik yangilash", "Обновлять автоматически", "Update automatically");
            yield return Row("forward", auto, T("Yangi versiya kompyuter bo‘sh turganda o‘zi o‘rnatiladi.", "Новая версия установится сама, когда компьютер не используется.", "New versions install by themselves while your PC is idle."), Toggle(s.AutoUpdate, auto, v => Set(x => x with { AutoUpdate = v })));
        }

        yield return Head(T("Holat", "Состояние", "Status"));
        padStatus = Text("", 14);
        var copy = new Button { Content = T("Ma’lumotni nusxalash", "Скопировать сведения", "Copy details") };
        copy.Click += (_, _) => { try { Clipboard.SetText(App.Details(c)); } catch (System.Runtime.InteropServices.ExternalException) { } };
        var st = new StackPanel { Orientation = Orientation.Horizontal };
        padStatus.Margin = new(0, 0, 14, 0);
        st.Children.Add(padStatus); st.Children.Add(copy);
        yield return Row("snip", "Touchpad", T("Windows precision touchpad kerak. Barmog‘ingizni qo‘ying: tepadagi rasmda ko‘rinadi.", "Нужен тачпад Windows Precision. Положите палец: он появится на картинке выше.", "A Windows precision touchpad is needed. Put a finger on it: it shows in the picture above."), st);
        yield return Foot(T("Administrator sifatida ochilgan dasturlar ustida ishlamaydi: Windows bunga ruxsat bermaydi.", "Поверх программ, запущенных от имени администратора, не работает: Windows это запрещает.", "It does not work on top of programs run as administrator: Windows does not allow it."));
    }

    void UpdateStatus()
    {
        if (padStatus is null) return;
        bool ok = c.Input.Pad.Count > 0;
        padStatus.Text = c.Input.Failure != null ? T("Bajarilmadi", "Не получилось", "Didn’t work") : ok ? T("Ulangan", "Подключён", "Connected") : T("Topilmadi", "Не найден", "Not found");
        padStatus.SetResourceReference(TextBlock.ForegroundProperty, ok ? "SystemFillColorSuccessBrush" : "SystemFillColorCautionBrush");
    }

    void DrawLive()
    {
        liveDirty = false;
        if (live is null) return;
        var s = c.Decorate(c.State) with { Active = null, Highlight = -1, Content = PadDraw.Content.None, Stroke = [], Finger = null, Time = 1.3 };
        var layout = s.Layout;
        if (fingers.Count > 0 && layout.ZoneAt(fingers[0].Pos) is { } z) s = s with { Active = z, Finger = fingers[0].Pos };
        live.Source = PadPicture(s, 660);
    }

    // ── Design ─────────────────────────────────────────────
    PadState Sample(PadStyle st, PadColor col) => c.Decorate(new PadState()) with
    {
        Style = st, Color = col, Layout = st.Layout() with { Enabled = c.Settings.Layout.Enabled }, Time = 1.3, Volume = 0.64, Active = c.Settings.Zones.Contains(Zone.Volume) ? Zone.Volume : null, Content = new(ContentKind.Level, Zone.Volume, 0.64),
    };

    IEnumerable<UIElement> Design()
    {
        var s = c.Settings;
        var w = new System.Windows.Controls.Primitives.UniformGrid { Columns = 3, Margin = new(-4) };
        foreach (var st in Enum.GetValues<PadStyle>())
        {
            var p = new StackPanel();
            p.Children.Add(Ui.Pad(Sample(st, s.Color), 216).With(i => { i.Width = double.NaN; }));
            p.Children.Add(Text(st.Title(), 13, bold: st == s.Style).With(t => { t.HorizontalAlignment = HorizontalAlignment.Center; t.Margin = new(0, 6, 0, 2); }));
            w.Children.Add(Tile(p, st == s.Style, st.Title(), () => Set(x => x with { Style = st }, true)).With(b => b.Margin = new(4)));
        }
        yield return w;
        yield return Foot(T("Dizayn bilan birga touchpaddagi joylar ham ko‘chadi: qayerda chizilgan bo‘lsa, barmoq o‘sha yerda ishlaydi.", "Вместе с дизайном меняются и места на тачпаде: палец работает там, где нарисован элемент.", "The touch areas move with the design: your finger works exactly where each control is drawn."));
        yield return Head(T("Ranglar", "Цвета", "Colours"));
        var r = new WrapPanel { Margin = new(-4) };
        foreach (var col in Enum.GetValues<PadColor>())
        {
            var pal = Palette.For(col, s.Style);
            var dots = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, FlowDirection = FlowDirection.LeftToRight };
            foreach (var k in new[] { pal.Bri, pal.Pick, pal.Vol })
                dots.Children.Add(new System.Windows.Shapes.Ellipse { Width = 22, Height = 22, Margin = new(-3, 0, -3, 0), Fill = new LinearGradientBrush(Wpf(k[0]), Wpf(k[1]), 90) });
            var p = new StackPanel { Width = 100 };
            p.Children.Add(dots);
            p.Children.Add(Text(col.Title(), 12, bold: col == s.Color).With(t => { t.HorizontalAlignment = HorizontalAlignment.Center; t.TextAlignment = TextAlignment.Center; t.Margin = new(0, 6, 0, 0); }));
            r.Children.Add(Tile(p, col == s.Color, col.Title(), () => Set(x => x with { Color = col }, true)).With(b => b.Margin = new(4)));
        }
        yield return r;
    }
    static Color Wpf(SkiaSharp.SKColor k) => Color.FromRgb(k.Red, k.Green, k.Blue);

    // ── Zones ──────────────────────────────────────────────
    IEnumerable<UIElement> Zones()
    {
        var s = c.Settings;
        var l = s.Layout;
        yield return Head(T("Faol zonalar", "Активные зоны", "Active zones")).With(h => h.Margin = new(2, 0, 0, 8));
        foreach (var (z, icon, note) in new[]
        {
            (Zone.Volume, "vol2", T("O‘ng chet: tepaga-pastga suring", "Правый край: ведите вверх-вниз", "Right edge: slide up or down")),
            (Zone.Brightness, "sun", T("Chap chet: tepaga-pastga suring", "Левый край: ведите вверх-вниз", "Left edge: slide up or down")),
            (Zone.Seek, "forward", l.Flipped ? T("Tepa chiziq: suring yoki uchiga bir marta teging", "Верхняя полоса: ведите или коснитесь конца", "Top strip: slide, or tap an end") : T("Past chet: suring yoki uchiga bir marta teging", "Нижний край: ведите или коснитесь конца", "Bottom edge: slide, or tap an end")),
            (Zone.Buttons, "app", l.Flipped ? T("Past chet: suring va barmoqni ko‘taring", "Нижний край: ведите и поднимите палец", "Bottom edge: slide, then lift your finger") : T("Tepa chiziq: suring va barmoqni ko‘taring", "Верхняя полоса: ведите и поднимите палец", "Top strip: slide, then lift your finger")),
            (Zone.Shape, "scribble", T("O‘rta qism: shakl chizing", "Середина: нарисуйте фигуру", "Middle: draw a shape")),
        })
            yield return Row(icon, z.Title(), note, Toggle(s.Zones.Contains(z), z.Title(), v => Set(x => x with { Zones = v ? [.. x.Zones, z] : [.. x.Zones.Where(q => q != z)] })));

        yield return Head(T("Ovoz va yorqinlik", "Громкость и яркость", "Volume and brightness"));
        string how = T("Boshqarish usuli", "Способ управления", "Control style");
        yield return Row(null, how, null, Choice([(false, T("Surish bilan (nisbiy)", "Скольжением (относительно)", "Slide (relative)")), (true, T("Barmoq turgan joy (aniq)", "По месту пальца (точно)", "Finger position (absolute)"))], s.AbsoluteLevels, how, v => Dispatcher.BeginInvoke(() => Set(x => x with { AbsoluteLevels = v }, true)), 260));
        if (!s.AbsoluteLevels)
        {
            string sens = T("Sezgirlik", "Чувствительность", "Sensitivity");
            var sl = new Slider { Minimum = 0.5, Maximum = 2, TickFrequency = 0.25, IsSnapToTickEnabled = true, Width = 220, Value = s.Sensitivity, Margin = new(10, 0, 10, 0) };
            System.Windows.Automation.AutomationProperties.SetName(sl, sens);
            sl.ValueChanged += (_, e) => Set(x => x with { Sensitivity = e.NewValue });
            var p = new StackPanel { Orientation = Orientation.Horizontal };
            p.Children.Add(Text(T("Past", "Низкая", "Low"), 12, soft: true)); p.Children.Add(sl); p.Children.Add(Text(T("Yuqori", "Высокая", "High"), 12, soft: true));
            yield return Row(null, sens, null, p);
        }
        yield return Head(T("Video", "Видео", "Video"));
        string seek = T("Video chizig‘i nimani o‘tkazadi", "Что листает полоса видео", "Video strip skips");
        yield return Row(null, seek, null, Choice([(SeekMode.Arrows, T("Video ichida (← → tugmalari)", "Внутри видео (клавиши ← →)", "Within a video (← → keys)")), (SeekMode.Tracks, T("Treklar orasida", "Между треками", "Between tracks"))], s.Seek, seek, v => Set(x => x with { Seek = v }), 260));
        yield return Foot(T("Video ichida: faol oynaga ← → tugmalari yuboriladi. YouTube va ko‘pchilik pleyerlar shu bilan bir necha soniyaga siljiydi.", "Внутри видео: активному окну отправляются клавиши ← →. YouTube и большинство плееров перематывают по ним на несколько секунд.", "Within a video: the ← → keys are sent to the active window. YouTube and most players skip a few seconds with them."));
    }

    // ── Buttons and shapes ─────────────────────────────────
    IEnumerable<UIElement> Buttons()
    {
        var s = c.Settings;
        yield return Card(Ui.Pad(c.Decorate(c.State) with { Active = Zone.Buttons, Highlight = -1, Content = PadDraw.Content.None, Stroke = [], Finger = null, Time = 1.3 }, 330).With(i => i.HorizontalAlignment = HorizontalAlignment.Center));
        for (int i = 0; i < 5; i++)
        {
            int k = i;
            yield return ActionRow(T("{0}-tugma", "Кнопка {0}", "Button {0}", i + 1), null, s.Buttons[i], a => Set(x => x with { Buttons = [.. x.Buttons.Select((b, j) => j == k ? a : b)] }, true));
        }
        yield return Foot(T("Barmoqni tugmalar bo‘ylab suring, keraklisida ko‘taring. Bekor qilish uchun touchpad o‘rtasiga suring.", "Ведите пальцем по кнопкам и поднимите на нужной. Для отмены уведите палец к середине.", "Slide along the buttons and lift on the one you want. To cancel, move your finger to the middle."));
        yield return Restore(() => Set(x => x with { Buttons = Settings.DefaultButtons }, true));
    }
    IEnumerable<UIElement> Shapes()
    {
        yield return Foot(T("Shaklni touchpad o‘rtasida bir harakatda chizing va barmoqni ko‘taring.", "Нарисуйте фигуру одним движением в середине тачпада и поднимите палец.", "Draw the shape in one stroke in the middle of the touchpad, then lift your finger.")).With(f => f.Margin = new(2, 0, 0, 10));
        foreach (var p in Enum.GetValues<PadShape>())
            yield return ActionRow(p.Title(), p.ToString(), c.Settings.Shape(p), a => Set(x => x with { Shapes = new(x.Shapes) { [p] = a } }, true));
        yield return Restore(() => Set(x => x with { Shapes = Settings.DefaultShapes }, true));
    }
    static Button Restore(Action f)
    {
        var b = new Button { Content = T("Boshlang‘ich holatga qaytarish", "Вернуть исходные", "Restore defaults"), Margin = new(0, 8, 0, 0), HorizontalAlignment = HorizontalAlignment.Left };
        b.Click += (_, _) => f();
        return b;
    }

    Border ActionRow(string title, string? icon, PadAction a, Action<PadAction> set)
    {
        var p = new StackPanel { Orientation = Orientation.Horizontal };
        if (a.Kind == ActionKind.OpenApp)
        {
            var b = new Button { Margin = new(0, 0, 8, 0), MaxWidth = 210 };
            var q = new StackPanel { Orientation = Orientation.Horizontal };
            if (Picture(AppIcons.For(a)) is { } im) q.Children.Add(new Image { Source = im, Width = 18, Height = 18, Margin = new(0, 0, 8, 0) });
            q.Children.Add(new TextBlock { Text = string.IsNullOrEmpty(a.Value) ? T("Tanlash…", "Выбрать…", "Choose…") : a.Title, TextTrimming = TextTrimming.CharacterEllipsis });
            b.Content = q;
            b.Click += (_, _) => { if (AppPicker.Pick(this) is { } e) set(new(ActionKind.OpenApp, e.Path, e.Name)); };
            p.Children.Add(b);
        }
        if (a.Kind == ActionKind.OpenUrl)
        {
            var t = new TextBox { Width = 210, Text = a.Value ?? "", Margin = new(0, 0, 8, 0), FlowDirection = FlowDirection.LeftToRight };
            System.Windows.Automation.AutomationProperties.SetName(t, T("Sayt", "Сайт", "Website"));
            void Commit() { if (t.Text.Trim() != (a.Value ?? "")) set(a with { Value = t.Text.Trim() }); }
            t.LostKeyboardFocus += (_, _) => Dispatcher.BeginInvoke(Commit);
            t.KeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Enter) Dispatcher.BeginInvoke(Commit); };
            t.ToolTip = "youtube.com";
            p.Children.Add(t);
        }
        p.Children.Add(Choice(Enum.GetValues<ActionKind>().Select(k => (k, k.Title())), a.Kind, title, k => Dispatcher.BeginInvoke(() =>
        {
            if (k == a.Kind) return;
            if (k == ActionKind.OpenApp) { if (AppPicker.Pick(this) is { } e) set(new(k, e.Path, e.Name)); else Show(Page, true); }
            else set(new(k));
        }), 210));
        return Row(icon ?? a.Icon, title, null, p);
    }
}
