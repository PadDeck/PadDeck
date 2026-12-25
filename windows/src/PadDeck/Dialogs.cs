using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using PadDraw;
using static PadDraw.L;
using static PadDeck.Ui;

namespace PadDeck;

/// <summary>First start: the language. The one Windows uses is already marked and a click shows it at once.</summary>
sealed class WelcomeWindow : Window
{
    readonly Controller c;
    public WelcomeWindow(Controller controller)
    {
        c = controller;
        Title = "PadDeck"; Icon = App.Logo; ResizeMode = ResizeMode.NoResize; SizeToContent = SizeToContent.WidthAndHeight;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        // However the window is closed, the marked language counts as chosen and is not asked again.
        Closed += (_, _) => { if (c.Settings.Language is null) c.Settings = c.Settings with { Language = L.Current }; };
        Build();
    }
    void Build()
    {
        FlowDirection = L.RightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        var s = new StackPanel { Width = 480, Margin = new(28, 24, 28, 28) };
        s.Children.Add(new Image { Source = App.Logo, Width = 84, Height = 84, Margin = new(0, 0, 0, 14) });
        foreach (var t in new[] { Text(T("Tilni tanlang", "Выберите язык", "Choose your language"), 22, bold: true), Text(T("Keyin sozlamalardan o‘zgartirsa bo‘ladi.", "Позже можно изменить в настройках.", "You can change this later in Settings."), 14, soft: true, top: 6) })
        { t.HorizontalAlignment = HorizontalAlignment.Center; t.TextAlignment = TextAlignment.Center; s.Children.Add(t); }
        var g = new System.Windows.Controls.Primitives.UniformGrid { Columns = 3, Margin = new(-4, 20, -4, 18), FlowDirection = FlowDirection.LeftToRight };
        foreach (var l in Enum.GetValues<Lang>())
            g.Children.Add(Tile(Text(L.Title(l), 14, bold: l == L.Current).With(t => { t.HorizontalAlignment = HorizontalAlignment.Center; t.Margin = new(0, 5, 0, 5); }), l == L.Current, L.Title(l),
                () => { c.Settings = c.Settings with { Language = l }; Build(); }).With(b => b.Margin = new(4)));
        s.Children.Add(g);
        var go = new Button { Content = T("Davom etish", "Продолжить", "Continue"), IsDefault = true, HorizontalAlignment = HorizontalAlignment.Stretch, Height = 40, FontSize = 15 };
        go.SetResourceReference(StyleProperty, "AccentButtonStyle");
        go.Click += (_, _) => Close();
        s.Children.Add(go);
        Content = s;
    }
}

/// <summary>Installed apps with a search box; any other program through "Browse".</summary>
sealed class AppPicker : Window
{
    AppEntry? chosen;
    List<AppEntry> all = [];
    readonly ListBox list = new() { BorderThickness = new(0) };
    readonly TextBox find = new() { Margin = new(0, 0, 0, 10) };

    public static AppEntry? Pick(Window owner)
    {
        var w = new AppPicker { Owner = owner, FlowDirection = owner.FlowDirection };
        return w.ShowDialog() == true ? w.chosen : null;
    }
    public AppPicker()
    {
        Title = T("Ochiladigan ilovani tanlang", "Выберите приложение для запуска", "Choose the app to open");
        Width = 460; Height = 560; WindowStartupLocation = WindowStartupLocation.CenterOwner; Icon = App.Logo; ShowInTaskbar = false;
        var g = new DockPanel { Margin = new(18) };
        var bar = new DockPanel { Margin = new(0, 12, 0, 0), LastChildFill = false };
        var browse = new Button { Content = T("Boshqa dastur…", "Другая программа…", "Another program…") };
        var ok = new Button { Content = T("Tanlash", "Выбрать", "Choose"), IsDefault = true, MinWidth = 110 };
        ok.SetResourceReference(StyleProperty, "AccentButtonStyle");
        DockPanel.SetDock(browse, Dock.Left); DockPanel.SetDock(ok, Dock.Right);
        bar.Children.Add(browse); bar.Children.Add(ok);
        DockPanel.SetDock(bar, Dock.Bottom); DockPanel.SetDock(find, Dock.Top);
        g.Children.Add(bar); g.Children.Add(find); g.Children.Add(list);
        Content = g;
        System.Windows.Automation.AutomationProperties.SetName(find, T("Qidiruv", "Поиск", "Search"));
        find.TextChanged += (_, _) => Filter();
        list.MouseDoubleClick += (_, _) => Done();
        ok.Click += (_, _) => Done();
        browse.Click += (_, _) =>
        {
            var d = new Microsoft.Win32.OpenFileDialog { Filter = "*.exe;*.lnk|*.exe;*.lnk|*.*|*.*", DereferenceLinks = false };
            if (d.ShowDialog(this) == true) { chosen = new(System.IO.Path.GetFileNameWithoutExtension(d.FileName), d.FileName); DialogResult = true; }
        };
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); if (e.Key == Key.Down && find.IsKeyboardFocused) { list.Focus(); list.SelectedIndex = Math.Min(1, list.Items.Count - 1); } };
        Loaded += (_, _) => { find.Focus(); Dispatcher.BeginInvoke(DispatcherPriority.Background, () => { all = AppIcons.Installed(); Filter(); }); };
    }
    void Filter()
    {
        list.Items.Clear();
        foreach (var a in all.Where(a => a.Name.Contains(find.Text.Trim(), StringComparison.CurrentCultureIgnoreCase)))
        {
            var p = new StackPanel { Orientation = Orientation.Horizontal };
            var im = new Image { Width = 24, Height = 24, Margin = new(0, 0, 12, 0) };
            // Icons load as the rows come into view; hundreds at once would freeze the window.
            im.Loaded += (_, _) => Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, () => { if (im.Source is null) im.Source = Picture(AppIcons.For(new(ActionKind.OpenApp, a.Path))); });
            p.Children.Add(im); p.Children.Add(Text(a.Name));
            list.Items.Add(new ListBoxItem { Content = p, Tag = a });
        }
        if (list.Items.Count > 0) list.SelectedIndex = 0;
    }
    void Done() { if (list.SelectedItem is ListBoxItem { Tag: AppEntry a }) { chosen = a; DialogResult = true; } }
}

/// <summary>The pieces shared by the version card and the "update required" window.</summary>
static class UpdateParts
{
    internal static void Open(string url) { try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true }); } catch (System.ComponentModel.Win32Exception) { } }
    internal static TextBlock Line(string s, double size = 14, bool bold = false, bool soft = false, double top = 0) => Text(s, size, bold, soft, top).With(t => { t.TextAlignment = TextAlignment.Center; t.HorizontalAlignment = HorizontalAlignment.Center; });
    internal static Button Go(string s, Action f)
    {
        var b = new Button { Content = s, HorizontalAlignment = HorizontalAlignment.Stretch, Height = 36, Margin = new(0, 12, 0, 0), IsDefault = true };
        b.SetResourceReference(FrameworkElement.StyleProperty, "AccentButtonStyle");
        b.Click += (_, _) => f();
        return b;
    }
    static TextBlock Link(string s, string url)
    {
        var h = new System.Windows.Documents.Hyperlink(new System.Windows.Documents.Run(s));
        h.Click += (_, _) => Open(url);
        var t = Line("", 13, top: 12); t.Inlines.Add(h);
        return t;
    }
    static ProgressBar Busy() => new() { IsIndeterminate = true, Margin = new(0, 14, 0, 0) };
    static string GitHub => T("GitHub’dan yuklash", "Скачать с GitHub", "Get it from GitHub");
    static string Source => T("Bu nusxa koddan yig‘ilgan. O‘rniga rasmiy versiya o‘rnatiladi.", "Эта копия собрана из исходников. Её заменит официальная версия.", "This copy was built from source. The official version replaces it.");
    static string Update => T("Yangilash", "Обновить", "Update");
    static string Updating => T("Yangilanmoqda…", "Обновление…", "Updating…");

    public static StackPanel About(Updater u)
    {
        var s = new StackPanel();
        s.Children.Add(new Image { Source = App.Logo, Width = 72, Height = 72, Margin = new(0, 0, 0, 10) });
        s.Children.Add(Line("PadDeck", 20, bold: true));
        s.Children.Add(Line(T("Versiya {0}", "Версия {0}", "Version {0}", App.Version), 14, soft: true, top: 2));
        switch (u.Step)
        {
            case UpdateStep.Checking: s.Children.Add(Line(T("Tekshirilmoqda…", "Проверка…", "Checking…"), top: 12)); s.Children.Add(Busy()); break;
            case UpdateStep.Working: s.Children.Add(Line(Updating, top: 12)); s.Children.Add(Busy()); break;
            case UpdateStep.Available:
                s.Children.Add(Line(T("Yangi versiya: {0}", "Новая версия: {0}", "New version: {0}", u.Next!.Version), bold: true, top: 12));
                s.Children.Add(Go(Update, () => _ = u.Install(u.Next!)));
                if (!u.Official) s.Children.Add(Line(Source, 12, soft: true, top: 8));
                break;
            case UpdateStep.Failed:
                s.Children.Add(Line(u.Problem, top: 12).Res(TextBlock.ForegroundProperty, "SystemFillColorCautionBrush"));
                s.Children.Add(Go(T("Qayta tekshirish", "Проверить снова", "Try again"), () => _ = u.Check(false)));
                if (u.Next != null) s.Children.Add(Link(GitHub, PadCore.Updates.Page));
                break;
            default:
                if (u.Step == UpdateStep.UpToDate) s.Children.Add(Line(T("Eng yangi versiya", "Последняя версия", "Up to date"), top: 12).Res(TextBlock.ForegroundProperty, "SystemFillColorSuccessBrush"));
                s.Children.Add(Go(T("Yangilanishni tekshirish", "Проверить обновления", "Check for updates"), () => _ = u.Check(false)));
                break;
        }
        s.Children.Add(Link(T("Nima yangiliklar bor", "Что нового", "What’s new"), PadCore.Updates.Page));
        return s;
    }

    public static StackPanel Required(Updater u)
    {
        var s = new StackPanel { Width = 340, Margin = new(28, 24, 28, 24) };
        s.Children.Add(new Image { Source = App.Logo, Width = 76, Height = 76, Margin = new(0, 0, 0, 12) });
        s.Children.Add(Line(T("Yangilash kerak", "Нужно обновить", "Update required"), 22, bold: true));
        if (u is { Step: UpdateStep.Available or UpdateStep.Failed, Next: { } r })
        {
            s.Children.Add(Line(T("PadDeck ishlashda davom etishi uchun {0} versiyasini o‘rnating.", "Чтобы PadDeck продолжил работать, установите версию {0}.", "Install version {0} to keep using PadDeck.", r.Version), top: 10));
            if (!u.Official) s.Children.Add(Line(Source, 12, soft: true, top: 8));
            if (u.Step == UpdateStep.Failed) s.Children.Add(Line(u.Problem, top: 8).Res(TextBlock.ForegroundProperty, "SystemFillColorCautionBrush"));
            s.Children.Add(Go(Update, () => _ = u.Install(r)));
            s.Children.Add(Link(GitHub, PadCore.Updates.Page));
        }
        else { s.Children.Add(Line(Updating, top: 12)); s.Children.Add(Busy()); }
        return s;
    }
}

/// <summary>The same words and button in the settings and in the small window that asks now and then.</summary>
static class SupportParts
{
    public static StackPanel Body(bool logo, Action opened)
    {
        var s = new StackPanel();
        if (logo) s.Children.Add(new Image { Source = App.Logo, Width = 72, Height = 72, Margin = new(0, 0, 0, 12) });
        s.Children.Add(UpdateParts.Line(T("PadDeck sizga yoqdimi?", "Нравится PadDeck?", "Enjoying PadDeck?"), 20, bold: true));
        s.Children.Add(UpdateParts.Line(T("Ilova bepul. Rivojlanishiga yordam bermoqchi bo‘lsangiz, istalgan summada qo‘llab-quvvatlang.",
            "Приложение бесплатное. Если хотите помочь его развитию, поддержите любой суммой.", "The app is free. If you’d like to help it grow, support it with any amount."), soft: true, top: 8));
        s.Children.Add(UpdateParts.Go(T("PadDeck’ni qo‘llab-quvvatlash", "Поддержать PadDeck", "Support PadDeck"), () => { UpdateParts.Open(PadCore.Support.Page); opened(); }).With(b => b.Margin = new(0, 18, 0, 0)));
        s.Children.Add(UpdateParts.Line(T("Summani brauzerda ochiladigan sahifada tanlaysiz.", "Сумму вы выберете на странице, которая откроется в браузере.", "You choose the amount on the page that opens in your browser."), 12, soft: true, top: 10));
        return s;
    }
}

/// <summary>Asks at most once in 30 days. It never takes the keyboard from whoever is typing.</summary>
sealed class SupportWindow : Window
{
    public SupportWindow()
    {
        Title = "PadDeck"; Icon = App.Logo; ResizeMode = ResizeMode.NoResize; SizeToContent = SizeToContent.WidthAndHeight; Topmost = true; ShowActivated = false;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        FlowDirection = L.RightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        var later = new Button { Content = T("Keyinroq", "Позже", "Not now"), IsCancel = true, HorizontalAlignment = HorizontalAlignment.Stretch, Height = 34, Margin = new(0, 14, 0, 0) };
        later.Click += (_, _) => Close();
        var s = SupportParts.Body(true, Close); s.Width = 340; s.Margin = new(28, 24, 28, 24); s.Children.Add(later);
        Content = s;
    }
}

/// <summary>Shown only when a required version cannot go in by itself: a copy built from source, or a folder that cannot be written to.</summary>
sealed class RequiredWindow : Window
{
    public RequiredWindow(Updater u)
    {
        Title = "PadDeck"; Icon = App.Logo; ResizeMode = ResizeMode.NoResize; SizeToContent = SizeToContent.WidthAndHeight; Topmost = true;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        void Fill() { FlowDirection = L.RightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight; Content = UpdateParts.Required(u); }
        u.Changed += Fill;
        Closed += (_, _) => u.Changed -= Fill;
        Fill();
    }
}
