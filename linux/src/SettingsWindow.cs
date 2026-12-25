using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using PadCore;
using PadDraw;
using static PadDraw.L;
using static PadDeck.Ui;

namespace PadDeck;

enum Page { General, Design, Zones, Buttons, Shapes, Support }

sealed class SettingsWindow : PadWindow
{
    readonly Controller c;
    readonly Border body = new();
    readonly StackPanel nav = new() { Margin = new(8, 8, 4, 8), Spacing = 2 };
    ScrollViewer? scroll;
    Image? live;
    TextBlock? padStatus;
    List<Touch> fingers = [];
    bool liveDirty;
    public Page Page { get; private set; } = Page.General;

    public SettingsWindow(Controller controller)
    {
        c = controller;
        Width = 960; Height = 700; MinWidth = 780; MinHeight = 480;
        c.Fingers += OnFingers;
        c.StatusChanged += UpdateStatus;
        c.Link.Watch(true);
        var redraw = DispatcherTimer.Run(() => { if (liveDirty) DrawLive(); return true; }, TimeSpan.FromMilliseconds(33));
        Closed += (_, _) => { c.Fingers -= OnFingers; c.StatusChanged -= UpdateStatus; c.Link.Watch(false); redraw.Dispose(); };
        Build();
    }
    void OnFingers(List<Touch> t) { fingers = t; liveDirty = true; }

    /// <summary>Everything is made again: a language change alters every word.</summary>
    void Build()
    {
        Direction();
        (nav.Parent as Grid)?.Children.Clear();
        root = new Grid { ColumnDefinitions = new("230,*") };
        Grid.SetColumn(body, 1);
        root.Children.Add(nav); root.Children.Add(body);
        Content = root; tip = null;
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
        var at = keepScroll ? scroll?.Offset ?? default : default;
        Page = p; live = null; padStatus = null;
        nav.Children.Clear();
        var hs = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { Text("PadDeck", 16, bold: true), Text(App.Version, 12, soft: true) } };
        nav.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, Margin = new(10, 8, 0, 14), Children = { new Image { Source = App.Logo, Width = 36, Height = 36 }, hs } });
        foreach (var q in Enum.GetValues<Page>())
        {
            var s = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, Margin = new(6, 2, 0, 2), Children = {
                Ui.Icon(q switch { Page.General => "quick", Page.Design => "moon", Page.Zones => "taskview", Page.Buttons => "app", Page.Shapes => "Triangle", _ => "heart" }, 18), Text(PageName(q)) } };
            nav.Children.Add(Tile(s, false, PageName(q), () => Show(q), q == p ? "Pick" : null));
        }
        var page = new StackPanel { Margin = new(24, 16, 28, 28), MaxWidth = 860 };
        page.Children.Add(Text(PageName(p), 28, bold: true).With(t => t.Margin = new(0, 0, 0, 16)));
        foreach (var e in p switch { Page.General => General(), Page.Design => Design(), Page.Zones => Zones(), Page.Buttons => Buttons(), Page.Shapes => Shapes(), _ => [Card(SupportParts.Body(false, () => { }).With(b => { b.MaxWidth = 400; b.Margin = new(0, 18, 0, 18); }))] }) page.Children.Add(e);
        body.Child = scroll = new ScrollViewer { Content = page };
        if (keepScroll) { var s = scroll; Dispatcher.UIThread.Post(() => s.Offset = at, DispatcherPriority.Loaded); }
        UpdateStatus();
    }

    // ── The key hint ───────────────────────────────────────
    Grid root = null!;
    Canvas? tip;
    bool tipOn;
    Control? keyRow;

    /// <summary>Once, on the first look at the settings: everything is grey except the row where the key is chosen.</summary>
    internal void ShowKeyTip()
    {
        tipOn = true;
        if (Page != Page.General) Show(Page.General);
        if (tip != null) root.Children.Remove(tip);
        var dim = new Avalonia.Controls.Shapes.Path { Fill = new SolidColorBrush(0xBE383838) };
        var ring = new Border { BorderBrush = Brushes.White, BorderThickness = new(2), CornerRadius = new(11), IsHitTestVisible = false };
        var text = Line(T("Panel qaysi tugmani bosib turganda chiqishini shu yerdan o‘zingiz tanlaysiz", "Здесь можно выбрать, какую клавишу удерживать, чтобы появлялась панель", "Choose here which key to hold to open the panel"), 15, bold: true);
        text.Foreground = Brushes.Black; text.FlowDirection = FlowDirection;
        var ok = Push(T("Tushunarli", "Понятно", "Got it"), EndKeyTip, main: true).With(b => b.Margin = new(60, 12, 60, 0));
        var card = new Border { Child = new StackPanel { Children = { text, ok } }, Background = Brushes.White, CornerRadius = new(12), Padding = new(18, 16, 18, 16), Width = 340 };
        var arrow = new Avalonia.Controls.Shapes.Polygon { Fill = Brushes.White, IsHitTestVisible = false };
        // Left to right inside, whatever the language: the numbers below are measured from the left.
        var layer = tip = new Canvas { FlowDirection = FlowDirection.LeftToRight, Children = { dim, ring, card, arrow } };
        Grid.SetColumnSpan(layer, 2);
        root.Children.Add(layer);
        Rect was = default; Size full = default;
        void Place(object? s, EventArgs e)
        {
            if (tip != layer) { LayoutUpdated -= Place; return; }
            if (keyRow is not { Bounds.Width: > 0 } k || layer.Bounds.Width == 0 || k.TransformToVisual(layer) is not { } m) return;
            var r = new Rect(k.Bounds.Size).TransformToAABB(m).Inflate(3);
            if (r == was && full == layer.Bounds.Size) return;
            was = r; full = layer.Bounds.Size;
            // The hole is not part of the shape, so clicks there reach the list of keys.
            dim.Data = new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(new Rect(full)), new RectangleGeometry(r, 11, 11));
            ring.Width = r.Width; ring.Height = r.Height; Canvas.SetLeft(ring, r.X); Canvas.SetTop(ring, r.Y);
            card.Measure(Size.Infinity);
            double h = card.DesiredSize.Height, x = r.X + r.Width / 2;
            bool above = r.Y - 16 - h > 0;
            Canvas.SetLeft(card, x - 170); Canvas.SetTop(card, above ? r.Y - 16 - h : r.Bottom + 16);
            arrow.Points = above ? [new(x - 10, r.Y - 17), new(x, r.Y - 7), new(x + 10, r.Y - 17)] : [new(x - 10, r.Bottom + 17), new(x, r.Bottom + 7), new(x + 10, r.Bottom + 17)];
        }
        LayoutUpdated += Place;
        Dispatcher.UIThread.Post(() => { keyRow?.BringIntoView(); ok.Focus(); }, DispatcherPriority.Loaded);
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
    IEnumerable<Control> General()
    {
        var s = c.Settings;
        live = new Image { Width = 330, FlowDirection = FlowDirection.LeftToRight };
        RenderOptions.SetBitmapInterpolationMode(live, Avalonia.Media.Imaging.BitmapInterpolationMode.HighQuality);
        var t = new StackPanel { Margin = new(20, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        t.Children.Add(Text(T("{0} tugmasini bosib turing — touchpad boshqaruv paneliga aylanadi. Qo‘yib yuborsangiz, yana oddiy touchpad.",
            "Удерживайте {0} — тачпад станет панелью управления. Отпустите — снова обычный тачпад.", "Hold {0} and the touchpad becomes a control panel. Let go and it’s a normal touchpad again.", s.Trigger.Title()), 15));
        t.Children.Add(Text(T("Bekor qilish: Esc.", "Отмена: Esc.", "To cancel, press Esc."), 12, soft: true, top: 8));
        Grid.SetColumn(t, 1);
        yield return Card(new Grid { ColumnDefinitions = new("Auto,*"), Children = { live, t } });
        DrawLive();

        string lang = T("Til", "Язык", "Language");
        yield return Row("globe", lang, null, Choice(Enum.GetValues<Lang>().Select(l => (l, L.Title(l))), L.Current, lang, l => { c.Settings = c.Settings with { Language = l }; Build(); }));
        string on = T("PadDeck yoqilgan", "PadDeck включён", "PadDeck enabled");
        yield return Row("check", on, null, Toggle(s.Enabled, on, v => Set(x => x with { Enabled = v })));
        string key = T("Bosib turiladigan tugma", "Клавиша удержания", "Key to hold");
        yield return keyRow = Row("app", key, s.Trigger switch
        {
            TriggerKey.RightAlt => T("AltGr bilan yoziladigan harflar ishlatilsa, boshqa tugmani tanlang.", "Если вы набираете символы через AltGr, выберите другую клавишу.", "If you type characters with AltGr, choose another key."),
            TriggerKey.CapsLock => T("Bir marta tez bosilsa, Caps Lock odatdagidek ishlaydi.", "Быстрое нажатие работает как обычный Caps Lock.", "A quick tap still works as Caps Lock."),
            TriggerKey.LeftCtrl => T("Ctrl+C va boshqalar odatdagidek ishlaydi. Touchpadda Ctrl+bosish uchun o‘ng Ctrl’dan foydalaning.", "Ctrl+C и другие сочетания работают как обычно. Для Ctrl+щелчок на тачпаде используйте правый Ctrl.", "Ctrl+C and the like keep working. For Ctrl+click on the touchpad, use the right Ctrl."),
            _ => T("Boshqa tugmalar bilan birga bosilganda (masalan, Ctrl+C) odatdagidek ishlaydi.", "Сочетания вроде Ctrl+C работают как обычно.", "Shortcuts such as Ctrl+C keep working as usual."),
        }, Choice(Enum.GetValues<TriggerKey>().Select(k => (k, k.Title())), s.Trigger, key, k => { Set(x => x with { Trigger = k }, true); EndKeyTip(); }));
        string show = T("Ekranda panelni ko‘rsatish", "Показывать панель на экране", "Show the panel on screen");
        yield return Row("desktop", show, null, Toggle(s.ShowPanel, show, v => Set(x => x with { ShowPanel = v })));
        string login = T("Kompyuter bilan birga ochilsin", "Запускать при входе в систему", "Start when you log in");
        yield return Row("quick", login, null, Toggle(Autostart.Enabled, login, v => Autostart.Enabled = v));

        yield return Head(T("Holat", "Состояние", "Status"));
        padStatus = Text("");
        var copy = Push(T("Ma’lumotni nusxalash", "Скопировать сведения", "Copy details"), () => _ = Clipboard?.SetTextAsync($"PadDeck {App.Version}\n{System.Runtime.InteropServices.RuntimeInformation.OSDescription} {System.Runtime.InteropServices.RuntimeInformation.OSArchitecture}\nSession: {Environment.GetEnvironmentVariable("XDG_SESSION_TYPE")} {Environment.GetEnvironmentVariable("XDG_CURRENT_DESKTOP")}\nService: {(c.Link.Connected ? "on" : "off")}, touchpads {c.Link.Pads}, keyboards {c.Link.Keyboards}, held {c.Link.Taken}\nPanel: {(c.Panel.Works ? "ok" : "no display")}"));
        if (!c.Link.Connected) yield return Line("sudo systemctl start paddeck", 12, soft: true);
        yield return Row("snip", "Touchpad", T("Barmog‘ingizni touchpadga qo‘ying: tepadagi rasmda ko‘rinadi.", "Положите палец на тачпад: он появится на картинке выше.", "Put a finger on the touchpad: it shows in the picture above."), new StackPanel { Orientation = Orientation.Horizontal, Spacing = 14, Children = { padStatus, copy } });
    }

    void UpdateStatus()
    {
        if (padStatus is null) return;
        padStatus.Text = App.Status(c);
        padStatus.Res(TextBlock.ForegroundProperty, c.Link.Connected && c.Link.Pads > 0 && (!c.Settings.Enabled || c.Link.Taken > 0) ? "Good" : "Warn");
    }

    void DrawLive()
    {
        liveDirty = false;
        if (live is null) return;
        var s = c.Decorate(c.State) with { Active = null, Highlight = -1, Content = PadDraw.Content.None, Stroke = [], Finger = null, Time = 1.3 };
        if (fingers.Count > 0 && s.Layout.ZoneAt(fingers[0].Pos) is { } z) s = s with { Active = z, Finger = fingers[0].Pos };
        live.Source = PadPicture(s, 660);
    }

    // ── Design ─────────────────────────────────────────────
    PadState Sample(PadStyle st, PadColor col) => c.Decorate(new PadState()) with
    {
        Style = st, Color = col, Layout = st.Layout() with { Enabled = c.Settings.Layout.Enabled }, Time = 1.3, Volume = 0.64, Active = c.Settings.Zones.Contains(Zone.Volume) ? Zone.Volume : null, Content = new(ContentKind.Level, Zone.Volume, 0.64),
    };

    IEnumerable<Control> Design()
    {
        var s = c.Settings;
        var w = new Avalonia.Controls.Primitives.UniformGrid { Columns = 3, Margin = new(-4) };
        foreach (var st in Enum.GetValues<PadStyle>())
        {
            var p = new StackPanel();
            p.Children.Add(Ui.Pad(Sample(st, s.Color), 216).With(i => i.Width = double.NaN));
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
                dots.Children.Add(new Avalonia.Controls.Shapes.Ellipse { Width = 22, Height = 22, Margin = new(-3, 0, -3, 0), Fill = Two(k[0], k[1]) });
            var p = new StackPanel { Width = 100 };
            p.Children.Add(dots);
            p.Children.Add(Text(col.Title(), 12, bold: col == s.Color).With(t => { t.HorizontalAlignment = HorizontalAlignment.Center; t.TextAlignment = TextAlignment.Center; t.Margin = new(0, 6, 0, 0); }));
            r.Children.Add(Tile(p, col == s.Color, col.Title(), () => Set(x => x with { Color = col }, true)).With(b => b.Margin = new(4)));
        }
        yield return r;
    }
    static IBrush Two(SkiaSharp.SKColor a, SkiaSharp.SKColor b) => new LinearGradientBrush { StartPoint = new(0.5, 0, RelativeUnit.Relative), EndPoint = new(0.5, 1, RelativeUnit.Relative), GradientStops = { new(Color.FromRgb(a.Red, a.Green, a.Blue), 0), new(Color.FromRgb(b.Red, b.Green, b.Blue), 1) } };

    // ── Zones ──────────────────────────────────────────────
    IEnumerable<Control> Zones()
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
        yield return Row(null, how, null, Choice([(false, T("Surish bilan (nisbiy)", "Скольжением (относительно)", "Slide (relative)")), (true, T("Barmoq turgan joy (aniq)", "По месту пальца (точно)", "Finger position (absolute)"))], s.AbsoluteLevels, how, v => Set(x => x with { AbsoluteLevels = v }, true), 260));
        if (!s.AbsoluteLevels)
        {
            string sens = T("Sezgirlik", "Чувствительность", "Sensitivity");
            var sl = new Slider { Minimum = 0.5, Maximum = 2, TickFrequency = 0.25, IsSnapToTickEnabled = true, Width = 220, Value = s.Sensitivity, Margin = new(10, 0, 10, 0) };
            Avalonia.Automation.AutomationProperties.SetName(sl, sens);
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
    IEnumerable<Control> Buttons()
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
    IEnumerable<Control> Shapes()
    {
        yield return Foot(T("Shaklni touchpad o‘rtasida bir harakatda chizing va barmoqni ko‘taring.", "Нарисуйте фигуру одним движением в середине тачпада и поднимите палец.", "Draw the shape in one stroke in the middle of the touchpad, then lift your finger.")).With(f => f.Margin = new(2, 0, 0, 10));
        foreach (var p in Enum.GetValues<PadShape>())
            yield return ActionRow(p.Title(), p.ToString(), c.Settings.Shape(p), a => Set(x => x with { Shapes = new(x.Shapes) { [p] = a } }, true));
        yield return Restore(() => Set(x => x with { Shapes = Settings.DefaultShapes }, true));
    }
    static Button Restore(Action f) => Push(T("Boshlang‘ich holatga qaytarish", "Вернуть исходные", "Restore defaults"), f).With(b => { b.Margin = new(0, 8, 0, 0); b.HorizontalAlignment = HorizontalAlignment.Left; });

    Border ActionRow(string title, string? icon, PadAction a, Action<PadAction> set)
    {
        var p = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        async void Pick() { if (await AppPicker.Pick(this) is { } e) set(new(ActionKind.OpenApp, System.IO.Path.GetFileName(e.Path) is var n && Apps.Find(n) == e.Path ? n : e.Path, e.Name)); else Show(Page, true); }
        if (a.Kind == ActionKind.OpenApp)
        {
            var q = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            if (Picture(Apps.Icon(a)) is { } im) q.Children.Add(new Image { Source = im, Width = 18, Height = 18 });
            q.Children.Add(new TextBlock { Text = string.IsNullOrEmpty(a.Value) ? T("Tanlash…", "Выбрать…", "Choose…") : a.Title, TextTrimming = TextTrimming.CharacterEllipsis });
            p.Children.Add(Push("", Pick).With(b => { b.Content = q; b.MaxWidth = 210; }));
        }
        if (a.Kind == ActionKind.OpenUrl)
        {
            var t = new TextBox { Width = 210, Text = a.Value ?? "", FlowDirection = FlowDirection.LeftToRight, PlaceholderText = "youtube.com" };
            Avalonia.Automation.AutomationProperties.SetName(t, T("Sayt", "Сайт", "Website"));
            void Commit() { var v = (t.Text ?? "").Trim(); if (v != (a.Value ?? "")) Dispatcher.UIThread.Post(() => set(a with { Value = v })); }
            t.LostFocus += (_, _) => Commit();
            t.KeyDown += (_, e) => { if (e.Key == Avalonia.Input.Key.Enter) Commit(); };
            p.Children.Add(t);
        }
        p.Children.Add(Choice(Actions.Offered.Select(k => (k, k.Title())), a.Kind, title, k => { if (k == a.Kind) return; if (k == ActionKind.OpenApp) Pick(); else set(new(k)); }, 210));
        return Row(icon ?? a.Icon, title, null, p);
    }
}
