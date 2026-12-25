using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using PadDraw;
using SkiaSharp;

namespace PadDeck;

/// <summary>Small building blocks in the Windows 11 look.</summary>
static class Ui
{
    public static readonly Color Violet = Color.FromRgb(0x7B, 0x36, 0xE8);

    public static T Res<T>(this T e, DependencyProperty p, string key) where T : FrameworkElement { e.SetResourceReference(p, key); return e; }
    public static TextBlock Text(string s, double size = 14, bool bold = false, bool soft = false, double top = 0)
    {
        var t = new TextBlock { Text = s, FontSize = size, TextWrapping = TextWrapping.Wrap, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, Margin = new(0, top, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        return t.Res(TextBlock.ForegroundProperty, soft ? "TextFillColorSecondaryBrush" : "TextFillColorPrimaryBrush");
    }

    public static FrameworkElement Icon(string name, double size = 20, Brush? brush = null)
    {
        var (stroke, fill) = Icons.Data(name);
        var g = new Grid { Width = 24, Height = 24, FlowDirection = FlowDirection.LeftToRight };
        void Add(string d, bool filled)
        {
            if (d.Length == 0) return;
            var p = new System.Windows.Shapes.Path { Data = Geometry.Parse(d), StrokeThickness = filled ? 0.9 : 1.7, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round };
            if (brush != null) { p.Stroke = brush; if (filled) p.Fill = brush; }
            else { p.Res(System.Windows.Shapes.Shape.StrokeProperty, "TextFillColorPrimaryBrush"); if (filled) p.Res(System.Windows.Shapes.Shape.FillProperty, "TextFillColorPrimaryBrush"); }
            g.Children.Add(p);
        }
        Add(fill, true); Add(stroke, false);
        return new Viewbox { Child = g, Width = size, Height = size };
    }

    public static Border Card(UIElement child, double pad = 16)
    {
        var b = new Border { Child = child, CornerRadius = new(8), BorderThickness = new(1), Padding = new(pad, 12, pad, 12), Margin = new(0, 0, 0, 6) };
        return b.Res(Border.BackgroundProperty, "CardBackgroundFillColorDefaultBrush").Res(Border.BorderBrushProperty, "CardStrokeColorDefaultBrush");
    }

    /// <summary>A settings line: icon, title with a note under it, control on the far side.</summary>
    public static Border Row(string? icon, string title, string? note, UIElement? control)
    {
        var g = new Grid();
        g.ColumnDefinitions.Add(new() { Width = GridLength.Auto }); g.ColumnDefinitions.Add(new()); g.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        if (icon != null) g.Children.Add(new Border { Child = Icon(icon), Margin = new(0, 0, 16, 0), VerticalAlignment = VerticalAlignment.Center });
        var s = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new(0, 0, 16, 0), MinHeight = 0 };
        s.Children.Add(Text(title));
        if (note != null) s.Children.Add(Text(note, 12, soft: true, top: 2));
        Grid.SetColumn(s, 1); g.Children.Add(s);
        if (control is FrameworkElement c) { c.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(c, 2); g.Children.Add(c); }
        g.MinHeight = 34;
        return Card(g);
    }
    public static TextBlock Head(string s) => Text(s, 14, bold: true).With(t => t.Margin = new(2, 18, 0, 8));
    public static TextBlock Foot(string s) => Text(s, 12, soft: true).With(t => t.Margin = new(2, 4, 0, 6));
    public static T With<T>(this T x, Action<T> f) { f(x); return x; }

    const string Ns = "xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'";
    static readonly ControlTemplate Switch = (ControlTemplate)XamlReader.Parse($@"
<ControlTemplate {Ns} TargetType='CheckBox'>
  <Grid Background='Transparent' Width='44' Height='24' FlowDirection='LeftToRight'>
    <Border x:Name='track' Width='40' Height='20' CornerRadius='10' BorderThickness='1' Background='{{DynamicResource ControlAltFillColorSecondaryBrush}}' BorderBrush='{{DynamicResource ControlStrongStrokeColorDefaultBrush}}'/>
    <Ellipse x:Name='dot' Width='12' Height='12' HorizontalAlignment='Left' Margin='6,0,0,0' Fill='{{DynamicResource TextFillColorSecondaryBrush}}'/>
    <Border x:Name='focus' Margin='-3' CornerRadius='14' BorderThickness='2' BorderBrush='{{DynamicResource TextFillColorPrimaryBrush}}' Visibility='Collapsed'/>
  </Grid>
  <ControlTemplate.Triggers>
    <Trigger Property='IsChecked' Value='True'>
      <Setter TargetName='track' Property='Background' Value='{{DynamicResource AccentFillColorDefaultBrush}}'/>
      <Setter TargetName='track' Property='BorderBrush' Value='{{DynamicResource AccentFillColorDefaultBrush}}'/>
      <Setter TargetName='dot' Property='Fill' Value='{{DynamicResource TextOnAccentFillColorPrimaryBrush}}'/>
      <Setter TargetName='dot' Property='HorizontalAlignment' Value='Right'/>
      <Setter TargetName='dot' Property='Margin' Value='0,0,6,0'/>
    </Trigger>
    <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='focus' Property='Visibility' Value='Visible'/></Trigger>
  </ControlTemplate.Triggers>
</ControlTemplate>");
    /// <summary>A plain clickable surface: the content draws everything.</summary>
    static readonly ControlTemplate Bare = (ControlTemplate)XamlReader.Parse($@"
<ControlTemplate {Ns} TargetType='Button'>
  <Border x:Name='b' CornerRadius='8' BorderThickness='2' BorderBrush='{{TemplateBinding BorderBrush}}' Background='{{TemplateBinding Background}}' Padding='{{TemplateBinding Padding}}'>
    <ContentPresenter HorizontalAlignment='{{TemplateBinding HorizontalContentAlignment}}' VerticalAlignment='Center'/>
  </Border>
  <ControlTemplate.Triggers>
    <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='Opacity' Value='0.86'/></Trigger>
    <Trigger Property='IsPressed' Value='True'><Setter TargetName='b' Property='Opacity' Value='0.7'/></Trigger>
    <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='b' Property='BorderBrush' Value='{{DynamicResource TextFillColorPrimaryBrush}}'/></Trigger>
  </ControlTemplate.Triggers>
</ControlTemplate>");

    public static CheckBox Toggle(bool on, string name, Action<bool> set)
    {
        var c = new CheckBox { Template = Switch, MinWidth = 0, MinHeight = 0, Padding = new(0), IsChecked = on, Cursor = System.Windows.Input.Cursors.Hand };
        System.Windows.Automation.AutomationProperties.SetName(c, name);
        c.Click += (_, _) => set(c.IsChecked == true);
        return c;
    }
    public static Button Tile(UIElement content, bool selected, string name, Action click)
    {
        var b = new Button { Template = Bare, Content = content, Cursor = System.Windows.Input.Cursors.Hand, Padding = new(6), BorderBrush = Brushes.Transparent, HorizontalContentAlignment = HorizontalAlignment.Stretch, HorizontalAlignment = HorizontalAlignment.Stretch };
        System.Windows.Automation.AutomationProperties.SetName(b, name);
        b.Res(Control.BackgroundProperty, "CardBackgroundFillColorDefaultBrush");
        if (selected) b.Res(Control.BorderBrushProperty, "AccentFillColorDefaultBrush");
        b.Click += (_, _) => click();
        return b;
    }
    public static ComboBox Choice<T>(IEnumerable<(T Value, string Title)> items, T now, string name, Action<T> set, double width = 230)
    {
        var l = items.ToList();
        var c = new ComboBox { Width = width, ItemsSource = l.Select(x => x.Title).ToList(), SelectedIndex = l.FindIndex(x => EqualityComparer<T>.Default.Equals(x.Value, now)) };
        System.Windows.Automation.AutomationProperties.SetName(c, name);
        c.SelectionChanged += (_, _) => { if (c.SelectedIndex >= 0) set(l[c.SelectedIndex].Value); };
        return c;
    }

    /// <summary>Copies a Skia drawing into a WPF picture.</summary>
    public static BitmapSource Picture(int w, int h, Action<SKCanvas> draw)
    {
        using var b = new SKBitmap(new SKImageInfo(w, h, SKColorType.Bgra8888, SKAlphaType.Premul));
        using (var c = new SKCanvas(b)) { c.Clear(SKColors.Transparent); draw(c); }
        var s = BitmapSource.Create(w, h, 96, 96, PixelFormats.Pbgra32, null, b.GetPixels(), b.ByteCount, b.RowBytes);
        s.Freeze();
        return s;
    }
    public static BitmapSource? Picture(SKImage? im) => im is null ? null : Picture(im.Width, im.Height, c => c.DrawImage(im, 0, 0, SKSamplingOptions.Default));

    /// <summary>The panel on a small wallpaper. <paramref name="width"/> in screen-independent pixels.</summary>
    public static Image Pad(PadState s, double width, double margin = 0.06)
    {
        var i = new Image { Width = width, Stretch = Stretch.Uniform, FlowDirection = FlowDirection.LeftToRight };
        RenderOptions.SetBitmapScalingMode(i, BitmapScalingMode.HighQuality);
        i.Source = PadPicture(s, (int)(width * 1.5), margin);
        return i;
    }
    public static BitmapSource PadPicture(PadState s, int w, double margin = 0.06)
    {
        int m = (int)(w * margin), ph = (int)((w - 2 * m) / 1.625), h = ph + 2 * m;
        return Picture(w, h, c =>
        {
            using var clip = new SKPath();
            using var wall = Wall(w, h);
            using var round = new SKRoundRect(new(0, 0, w, h), w * 0.02f);
            c.ClipRoundRect(round, SKClipOperation.Intersect, true);
            c.DrawBitmap(wall, 0, 0, SKSamplingOptions.Default);
            var r = SKRect.Create(m, m, w - 2 * m, ph);
            using var part = new SKBitmap();
            wall.ExtractSubset(part, SKRectI.Round(r));
            using var glass = PadPainter.Frost(part);
            PadPainter.Draw(c, r, s with { Backdrop = glass });
        });
    }
    static SKBitmap Wall(int w, int h)
    {
        var b = new SKBitmap(w, h);
        using var c = new SKCanvas(b);
        using var p = new SKPaint { Shader = SKShader.CreateLinearGradient(new(0, 0), new(w, h), [new(0xFF1B2A6B), new(0xFF4F6FE0), new(0xFFB79CF5)], SKShaderTileMode.Clamp) };
        c.DrawRect(0, 0, w, h, p);
        return b;
    }
}
