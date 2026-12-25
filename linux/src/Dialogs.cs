using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using PadDraw;
using static PadDraw.L;
using static PadDeck.Ui;

namespace PadDeck;

class PadWindow : Window
{
    protected PadWindow() { Title = "PadDeck"; Icon = App.WindowLogo; WindowStartupLocation = WindowStartupLocation.CenterScreen; this.Res(BackgroundProperty, "Page"); }
    protected void Fixed() { CanResize = false; SizeToContent = SizeToContent.WidthAndHeight; }
    protected void Direction() => FlowDirection = L.RightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
}

/// <summary>First start: the language. The one the system uses is already marked and a click shows it at once.</summary>
sealed class WelcomeWindow : PadWindow
{
    readonly Controller c;
    public WelcomeWindow(Controller controller)
    {
        c = controller;
        Fixed();
        // However the window is closed, the marked language counts as chosen and is not asked again.
        Closed += (_, _) => { if (c.Settings.Language is null) c.Settings = c.Settings with { Language = L.Current }; };
        Build();
    }
    void Build()
    {
        Direction();
        var s = new StackPanel { Width = 480, Margin = new(28, 24, 28, 28) };
        s.Children.Add(new Image { Source = App.Logo, Width = 84, Height = 84, Margin = new(0, 0, 0, 14) });
        s.Children.Add(Line(T("Tilni tanlang", "Выберите язык", "Choose your language"), 22, bold: true));
        s.Children.Add(Line(T("Keyin sozlamalardan o‘zgartirsa bo‘ladi.", "Позже можно изменить в настройках.", "You can change this later in Settings."), soft: true, top: 6));
        var g = new UniformGrid { Columns = 3, Margin = new(-4, 20, -4, 18), FlowDirection = FlowDirection.LeftToRight };
        foreach (var l in Enum.GetValues<Lang>())
            g.Children.Add(Tile(Line(L.Title(l), 14, bold: l == L.Current).With(t => t.Margin = new(0, 5, 0, 5)), l == L.Current, L.Title(l), () => { c.Settings = c.Settings with { Language = l }; Build(); }).With(b => b.Margin = new(4)));
        s.Children.Add(g);
        s.Children.Add(Push(T("Davom etish", "Продолжить", "Continue"), Close, main: true));
        Content = s;
    }
}

/// <summary>Installed apps with a search box.</summary>
sealed class AppPicker : PadWindow
{
    readonly ListBox list = new() { Background = Brushes.Transparent };
    readonly TextBox find = new() { Margin = new(0, 0, 0, 10) };
    List<AppEntry> all = [];

    public static Task<AppEntry?> Pick(Window owner) => new AppPicker { FlowDirection = owner.FlowDirection }.ShowDialog<AppEntry?>(owner);
    AppPicker()
    {
        Title = T("Ochiladigan ilovani tanlang", "Выберите приложение для запуска", "Choose the app to open");
        Width = 460; Height = 560; WindowStartupLocation = WindowStartupLocation.CenterOwner; ShowInTaskbar = false;
        var ok = Push(T("Tanlash", "Выбрать", "Choose"), Done, main: true).With(b => b.Margin = new(0, 12, 0, 0));
        DockPanel.SetDock(ok, Dock.Bottom); DockPanel.SetDock(find, Dock.Top);
        find.PlaceholderText = T("Qidiruv", "Поиск", "Search");
        Content = new DockPanel { Margin = new(18), Children = { ok, find, list } };
        list.ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<AppEntry>((a, _) =>
        {
            var p = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
            if (a is null) return p;
            p.Children.Add(new Image { Width = 24, Height = 24, Source = Picture(Apps.Icon(new(ActionKind.OpenApp, a.Path))) }); p.Children.Add(Text(a.Name));
            return p;
        });
        find.TextChanged += (_, _) => Filter();
        list.DoubleTapped += (_, _) => Done();
        KeyDown += (_, e) => { if (e.Key == Avalonia.Input.Key.Escape) Close(null); };
        Opened += async (_, _) => { find.Focus(); all = await Task.Run(Apps.Installed); Filter(); };
    }
    void Filter()
    {
        list.ItemsSource = all.Where(a => a.Name.Contains(find.Text?.Trim() ?? "", StringComparison.OrdinalIgnoreCase)).ToList();
        if (list.ItemCount > 0) list.SelectedIndex = 0;
    }
    void Done() { if (list.SelectedItem is AppEntry a) Close(a); }
}

/// <summary>The same words and button in the settings and in the small window that asks now and then.</summary>
static class SupportParts
{
    public static StackPanel Body(bool logo, Action opened)
    {
        var s = new StackPanel();
        if (logo) s.Children.Add(new Image { Source = App.Logo, Width = 72, Height = 72, Margin = new(0, 0, 0, 12) });
        s.Children.Add(Line(T("PadDeck sizga yoqdimi?", "Нравится PadDeck?", "Enjoying PadDeck?"), 20, bold: true));
        s.Children.Add(Line(T("Ilova bepul. Rivojlanishiga yordam bermoqchi bo‘lsangiz, istalgan summada qo‘llab-quvvatlang.",
            "Приложение бесплатное. Если хотите помочь его развитию, поддержите любой суммой.", "The app is free. If you’d like to help it grow, support it with any amount."), soft: true, top: 8));
        s.Children.Add(Push(T("PadDeck’ni qo‘llab-quvvatlash", "Поддержать PadDeck", "Support PadDeck"), () => { _ = Task.Run(() => Shell.Start("xdg-open", PadCore.Support.Page)); opened(); }, main: true).With(b => b.Margin = new(0, 18, 0, 0)));
        s.Children.Add(Line(T("Summani brauzerda ochiladigan sahifada tanlaysiz.", "Сумму вы выберете на странице, которая откроется в браузере.", "You choose the amount on the page that opens in your browser."), 12, soft: true, top: 10));
        return s;
    }
}

/// <summary>Asks at most once in 30 days. It never takes the keyboard from whoever is typing.</summary>
sealed class SupportWindow : PadWindow
{
    public SupportWindow()
    {
        Fixed(); Direction(); Topmost = true;
        var s = SupportParts.Body(true, Close); s.Width = 340; s.Margin = new(28, 24, 28, 24);
        s.Children.Add(Push(T("Keyinroq", "Позже", "Not now"), Close).With(b => { b.HorizontalAlignment = HorizontalAlignment.Stretch; b.Margin = new(0, 14, 0, 0); b.IsCancel = true; }));
        Content = s;
    }
}
