using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using PadDraw;
using SkiaSharp;

namespace PadDeck;

/// <summary>Small building blocks, the same look as on Windows, in light and dark.</summary>
static class Ui
{
    /// <summary>Light and dark value of every colour used.</summary>
    static readonly Dictionary<string, (uint Light, uint Dark)> Colours = new()
    {
        ["Page"] = (0xFFF5F5F7, 0xFF1F1F22), ["Card"] = (0xFFFFFFFF, 0xFF2B2B2F), ["Edge"] = (0xFFE4E4E8, 0xFF3A3A40), ["Text"] = (0xFF1C1C1E, 0xFFF4F4F6), ["Soft"] = (0xFF6A6A72, 0xFFA5A5AE),
        ["Pick"] = (0x14000000, 0x1AFFFFFF), ["Accent"] = (0xFF7B36E8, 0xFFA87BFF), ["Good"] = (0xFF15803D, 0xFF5BD68A), ["Warn"] = (0xFFB45309, 0xFFFBBF5C),
    };
    public static void Install(Application app)
    {
        var (l, d) = (new ResourceDictionary(), new ResourceDictionary());
        foreach (var (k, v) in Colours) { l["Pad" + k] = new SolidColorBrush(v.Light); d["Pad" + k] = new SolidColorBrush(v.Dark); }
        app.Resources["SystemAccentColor"] = Color.FromUInt32(0xFF7B36E8); app.Resources["SystemAccentColorDark1"] = Color.FromUInt32(0xFF6A2BD0); app.Resources["SystemAccentColorLight1"] = Color.FromUInt32(0xFF9155F0);
        app.Resources.ThemeDictionaries[Avalonia.Styling.ThemeVariant.Light] = l;
        app.Resources.ThemeDictionaries[Avalonia.Styling.ThemeVariant.Dark] = d;
    }

    public static T Res<T>(this T e, AvaloniaProperty p, string key) where T : Control { e.Bind(p, e.GetResourceObservable("Pad" + key)); return e; }
    public static T With<T>(this T x, Action<T> f) { f(x); return x; }
    public static TextBlock Text(string s, double size = 14, bool bold = false, bool soft = false, double top = 0) =>
        new TextBlock { Text = s, FontSize = size, TextWrapping = TextWrapping.Wrap, FontWeight = bold ? FontWeight.SemiBold : FontWeight.Normal, Margin = new(0, top, 0, 0), VerticalAlignment = VerticalAlignment.Center }.Res(TextBlock.ForegroundProperty, soft ? "Soft" : "Text");
    public static TextBlock Line(string s, double size = 14, bool bold = false, bool soft = false, double top = 0) => Text(s, size, bold, soft, top).With(t => { t.TextAlignment = TextAlignment.Center; t.HorizontalAlignment = HorizontalAlignment.Center; });
    public static TextBlock Head(string s) => Text(s, 14, bold: true).With(t => t.Margin = new(2, 18, 0, 8));
    public static TextBlock Foot(string s) => Text(s, 12, soft: true).With(t => t.Margin = new(2, 4, 0, 6));

    public static Control Icon(string name, double size = 20)
    {
        var (stroke, fill) = Icons.Data(name);
        var g = new Grid { Width = 24, Height = 24, FlowDirection = FlowDirection.LeftToRight };
        void Add(string d, bool filled)
        {
            if (d.Length == 0) return;
            var p = new Avalonia.Controls.Shapes.Path { Data = Geometry.Parse(d), StrokeThickness = filled ? 0.9 : 1.7, StrokeLineCap = PenLineCap.Round, StrokeJoin = PenLineJoin.Round }.Res(Shape.StrokeProperty, "Text");
            if (filled) p.Res(Shape.FillProperty, "Text");
            g.Children.Add(p);
        }
        Add(fill, true); Add(stroke, false);
        return new Viewbox { Child = g, Width = size, Height = size };
    }

    public static Border Card(Control child) =>
        new Border { Child = child, CornerRadius = new(10), BorderThickness = new(1), Padding = new(16, 12, 16, 12), Margin = new(0, 0, 0, 6) }.Res(Border.BackgroundProperty, "Card").Res(Border.BorderBrushProperty, "Edge");

    /// <summary>A settings line: icon, title with a note under it, control on the far side.</summary>
    public static Border Row(string? icon, string title, string? note, Control? control)
    {
        var g = new Grid { ColumnDefinitions = new("Auto,*,Auto"), MinHeight = 34 };
        if (icon != null) g.Children.Add(new Border { Child = Icon(icon), Margin = new(0, 0, 16, 0), VerticalAlignment = VerticalAlignment.Center });
        var s = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new(0, 0, 16, 0) };
        s.Children.Add(Text(title));
        if (note != null) s.Children.Add(Text(note, 12, soft: true, top: 2));
        Grid.SetColumn(s, 1); g.Children.Add(s);
        if (control != null) { control.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(control, 2); g.Children.Add(control); }
        return Card(g);
    }

    public static ToggleSwitch Toggle(bool on, string name, Action<bool> set)
    {
        var c = new ToggleSwitch { IsChecked = on, OnContent = null, OffContent = null, MinWidth = 0, Cursor = new(StandardCursorType.Hand), FlowDirection = FlowDirection.LeftToRight };
        AutomationProperties.SetName(c, name);
        c.IsCheckedChanged += (_, _) => set(c.IsChecked == true);
        return c;
    }
    public static Button Tile(Control content, bool selected, string name, Action click, string? back = "Card")
    {
        var b = new Button { Background = Brushes.Transparent, Content = content, Cursor = new(StandardCursorType.Hand), Padding = new(6), CornerRadius = new(10), BorderThickness = new(2), HorizontalContentAlignment = HorizontalAlignment.Stretch, HorizontalAlignment = HorizontalAlignment.Stretch };
        if (back != null) b.Res(Avalonia.Controls.Primitives.TemplatedControl.BackgroundProperty, back);
        if (selected) b.Res(Avalonia.Controls.Primitives.TemplatedControl.BorderBrushProperty, "Accent"); else b.BorderBrush = Brushes.Transparent;
        AutomationProperties.SetName(b, name);
        b.Click += (_, _) => click();
        return b;
    }
    public static Button Push(string text, Action click, bool main = false)
    {
        var b = new Button { Content = text, CornerRadius = new(8), Padding = new(14, 7, 14, 7), HorizontalContentAlignment = HorizontalAlignment.Center, Cursor = new(StandardCursorType.Hand) };
        if (main) { b.Classes.Add("accent"); b.HorizontalAlignment = HorizontalAlignment.Stretch; b.MinHeight = 38; b.IsDefault = true; }
        b.Click += (_, _) => click();
        return b;
    }
    public static ComboBox Choice<T>(IEnumerable<(T Value, string Title)> items, T now, string name, Action<T> set, double width = 230)
    {
        var l = items.ToList();
        var c = new ComboBox { Width = width, ItemsSource = l.Select(x => x.Title).ToList(), SelectedIndex = l.FindIndex(x => EqualityComparer<T>.Default.Equals(x.Value, now)) };
        AutomationProperties.SetName(c, name);
        c.SelectionChanged += (_, _) => { if (c.SelectedIndex >= 0) { var v = l[c.SelectedIndex].Value; Avalonia.Threading.Dispatcher.UIThread.Post(() => set(v)); } };
        return c;
    }

    /// <summary>Copies a Skia drawing into a picture for a window.</summary>
    public static Bitmap Picture(int w, int h, Action<SKCanvas> draw)
    {
        using var b = new SKBitmap(new SKImageInfo(w, h, SKColorType.Bgra8888, SKAlphaType.Premul));
        using (var c = new SKCanvas(b)) { c.Clear(SKColors.Transparent); draw(c); }
        return new Bitmap(PixelFormat.Bgra8888, AlphaFormat.Premul, b.GetPixels(), new(w, h), new(96, 96), b.RowBytes);
    }
    public static Bitmap? Picture(SKImage? im) => im is null ? null : Picture(im.Width, im.Height, c => c.DrawImage(im, 0, 0, SKSamplingOptions.Default));

    /// <summary>The panel on a small wallpaper. <paramref name="width"/> in screen-independent pixels.</summary>
    public static Image Pad(PadState s, double width)
    {
        var i = new Image { Width = width, Stretch = Stretch.Uniform, FlowDirection = FlowDirection.LeftToRight, Source = PadPicture(s, (int)(width * 2)) };
        RenderOptions.SetBitmapInterpolationMode(i, BitmapInterpolationMode.HighQuality);
        return i;
    }
    public static Bitmap PadPicture(PadState s, int w)
    {
        int m = (int)(w * 0.06), ph = (int)((w - 2 * m) / 1.625), h = ph + 2 * m;
        return Picture(w, h, c =>
        {
            using var wall = new SKBitmap(w, h);
            using (var k = new SKCanvas(wall))
            using (var p = new SKPaint { Shader = SKShader.CreateLinearGradient(new(0, 0), new(w, h), [new(0xFF1B2A6B), new(0xFF4F6FE0), new(0xFFB79CF5)], SKShaderTileMode.Clamp) }) k.DrawRect(0, 0, w, h, p);
            using var round = new SKRoundRect(new(0, 0, w, h), w * 0.02f);
            c.ClipRoundRect(round, SKClipOperation.Intersect, true);
            c.DrawBitmap(wall, 0, 0);
            var r = SKRect.Create(m, m, w - 2 * m, ph);
            using var part = new SKBitmap();
            wall.ExtractSubset(part, SKRectI.Round(r));
            using var glass = PadPainter.Frost(part);
            PadPainter.Draw(c, r, s with { Backdrop = glass });
        });
    }
}
