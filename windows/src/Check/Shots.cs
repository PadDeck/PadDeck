using PadCore;
using PadDraw;
using SkiaSharp;

namespace Check;

/// <summary>Draws the designs into PNG files, on any OS.</summary>
static class Shots
{
    public static readonly ButtonFace[] Faces = [new("notepad", "Notepad"), new("snip", "Skrinshot"), new("desktop", "Ish stoli"), new("playpause", "Play/Pauza"), new("vol0", "Ovozsiz")];

    public static PadState State(PadStyle st, PadColor col, int scene, double time = 1.3)
    {
        var l = st.Layout();
        Pt In(Zone z, double x, double y) { var r = l.Rect(z); return new(r.X + r.W * x, r.Y + r.H * y); }
        var s = new PadState { Style = st, Color = col, Layout = l, Buttons = Faces, Time = time, VolumeText = "Ovoz", BrightnessText = "Yorqinlik", DrawHint = "Shakl chizing", ForwardText = "Oldinga", BackText = "Orqaga" };
        switch (scene)
        {
            case 1: return s with { Active = Zone.Volume, Finger = In(Zone.Volume, 0.5, 0.64), Volume = 0.64, Content = new(ContentKind.Level, Zone.Volume, 0.64) };
            case 2: return s with { Active = Zone.Buttons, Finger = In(Zone.Buttons, 0.3, 0.5), Highlight = 1, Content = new(ContentKind.Buttons, Index: 1) };
            case 3: return s with { Active = Zone.Seek, Finger = In(Zone.Seek, 0.68, 0.5), Content = new(ContentKind.Seek, Index: 1) };
            case 4:
                var r = l.Rect(Zone.Shape);
                double ry = r.H * 0.36, rx = ry / l.Aspect;
                var c = Enumerable.Range(0, 50).Select(i => { double a = Math.PI / 2 - i / 60.0 * 2 * Math.PI; return new Pt(r.MidX + rx * Math.Cos(a), r.MidY + ry * Math.Sin(a)); }).ToArray();
                return s with { Active = Zone.Shape, Finger = c[^1], Stroke = c };
            case 5: return s with { Volume = 0, Brightness = null, Content = new(ContentKind.Message, Icon: "warn", Text: "Shakl tanilmadi", Ok: false) };
            default: return s;
        }
    }

    /// <summary>A desktop-like picture to judge the glass against.</summary>
    public static SKBitmap Wallpaper(int w, int h)
    {
        var b = new SKBitmap(w, h);
        using var c = new SKCanvas(b);
        using var p = new SKPaint { Shader = SKShader.CreateLinearGradient(new(0, 0), new(w, h), [new(0xFF0A2A6B), new(0xFF1F6FD0), new(0xFF7FC4FF)], SKShaderTileMode.Clamp), IsAntialias = true };
        c.DrawRect(0, 0, w, h, p);
        for (int i = 0; i < 7; i++)
        {
            using var q = new SKPaint { IsAntialias = true, Shader = SKShader.CreateLinearGradient(new(0, 0), new(w, 0), [new((uint)(0xAA2B7BE4 + i * 0x0A0800)), new(0x66BFE6FF)], SKShaderTileMode.Clamp), MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, 6) };
            c.Save(); c.Translate(w * 0.5f, h * 0.62f); c.RotateDegrees(i * 24 - 70); c.DrawOval(w * 0.14f, 0, w * 0.30f, h * 0.13f, q); c.Restore();
        }
        return b;
    }
    /// <summary>The same blur the app applies to the screen behind the panel.</summary>
    public static SKImage Backdrop(SKBitmap screen, SKRectI pad) { using var part = new SKBitmap(); screen.ExtractSubset(part, pad); return PadPainter.Frost(part); }

    static void Panel(SKCanvas c, SKBitmap wall, SKRect at, PadState s)
    {
        using var glass = Backdrop(wall, SKRectI.Round(at));
        PadPainter.Draw(c, at, s with { Backdrop = glass });
    }
    static void Save(SKBitmap b, string path) { using var d = b.Encode(SKEncodedImageFormat.Png, 95); using var f = File.Create(path); d.SaveTo(f); }

    public static void Run(string dir)
    {
        Directory.CreateDirectory(dir);
        var styles = Enum.GetValues<PadStyle>();
        const int W = 640, H = 420, M = 30;
        Parallel.For(0, (styles.Length + 2) / 3, page =>
        {
            // Rows: designs; columns: resting, volume, button, shape.
            using var b = Wallpaper(W * 4, H * 3);
            using var wall = b.Copy();
            using var c = new SKCanvas(b);
            for (int r = 0; r < Math.Min(3, styles.Length - page * 3); r++) for (int k = 0; k < 4; k++)
                Panel(c, wall, SKRect.Create(k * W + M, r * H + 25, W - 2 * M, (W - 2 * M) / 1.625f), State(styles[page * 3 + r], PadColor.Asl, new[] { 0, 1, 2, 4 }[k]));
            Save(b, $"{dir}/dizayn{page + 1}.png");
        });
        Parallel.ForEach(styles, st =>
        {
            using var b = Wallpaper(1200, 860);
            using var wall = b.Copy();
            using var c = new SKCanvas(b);
            Panel(c, wall, SKRect.Create(110, 128, 980, 980 / 1.625f), State(st, PadColor.Asl, 1));
            Save(b, $"{dir}/{(int)st + 1}_{st}.png");
        });
    }
}
