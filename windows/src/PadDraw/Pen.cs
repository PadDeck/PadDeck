using SkiaSharp;
using SkiaSharp.HarfBuzz;

namespace PadDraw;

/// <summary>Small drawing vocabulary shared by all designs. Units: the pad is 600 wide.</summary>
sealed class Pen(SKCanvas c)
{
    public readonly SKCanvas C = c;

    public static SKColor A(SKColor k, double a) => k.WithAlpha((byte)Math.Clamp(a * k.Alpha, 0, 255));
    public static SKColor W(double a) => SKColors.White.WithAlpha((byte)(a * 255));
    public static SKColor B(double a) => SKColors.Black.WithAlpha((byte)(a * 255));
    public static SKColor Hex(uint h) => new(0xFF000000 | h);
    public static SKColor Mix(SKColor a, SKColor b, double t) => new((byte)(a.Red + (b.Red - a.Red) * t), (byte)(a.Green + (b.Green - a.Green) * t), (byte)(a.Blue + (b.Blue - a.Blue) * t), (byte)(a.Alpha + (b.Alpha - a.Alpha) * t));
    public static SKRect Inset(SKRect r, float dx, float dy) => new(r.Left + dx, r.Top + dy, r.Right - dx, r.Bottom - dy);
    public static SKRect Inset(SKRect r, float d) => Inset(r, d, d);
    public static SKRect At(float cx, float cy, float w, float h) => new(cx - w / 2, cy - h / 2, cx + w / 2, cy + h / 2);

    public static SKShader Down(SKRect r, params SKColor[] k) => SKShader.CreateLinearGradient(new(r.MidX, r.Top), new(r.MidX, r.Bottom), k, SKShaderTileMode.Clamp);
    public static SKShader Across(SKRect r, params SKColor[] k) => SKShader.CreateLinearGradient(new(r.Left, r.MidY), new(r.Right, r.MidY), k, SKShaderTileMode.Clamp);
    public static SKShader Sweep(SKRect r, SKColor[] k, double turn = 0) => SKShader.CreateSweepGradient(new(r.MidX, r.MidY), k, null, SKMatrix.CreateRotationDegrees((float)(turn * 360), r.MidX, r.MidY));

    public void Fill(SKRect r, float rad, SKColor k, float blur = 0) { using var p = new SKPaint { IsAntialias = rad > 0 || blur > 0, Color = k }; Blur(p, blur); C.DrawRoundRect(r, rad, rad, p); }
    public void Fill(SKRect r, float rad, SKShader s, double alpha = 1) { using (s) using (var p = new SKPaint { IsAntialias = true, Shader = s, Color = W(alpha) }) C.DrawRoundRect(r, rad, rad, p); }
    public void Edge(SKRect r, float rad, SKColor k, float w = 1, float blur = 0) { using var p = Line(k, w); Blur(p, blur); r = Inset(r, w / 2); C.DrawRoundRect(r, rad - w / 2, rad - w / 2, p); }
    public void Edge(SKRect r, float rad, SKShader s, float w = 1, float blur = 0, double alpha = 1) { using (s) using (var p = Line(W(alpha), w)) { p.Shader = s; Blur(p, blur); r = Inset(r, w / 2); C.DrawRoundRect(r, rad - w / 2, rad - w / 2, p); } }
    public void Dot(float x, float y, float r, SKColor k, float blur = 0) { using var p = new SKPaint { IsAntialias = true, Color = k }; Blur(p, blur); C.DrawCircle(x, y, r, p); }
    public void Dot(float x, float y, float r, SKShader s) { using (s) using (var p = new SKPaint { IsAntialias = true, Shader = s }) C.DrawCircle(x, y, r, p); }
    public void Ring(float x, float y, float r, SKColor k, float w) { using var p = Line(k, w); C.DrawCircle(x, y, r, p); }
    public void Seg(float x0, float y0, float x1, float y1, SKColor k, float w = 1, bool round = true) { using var p = Line(k, w); if (!round) { p.StrokeCap = SKStrokeCap.Butt; p.IsAntialias = false; } C.DrawLine(x0, y0, x1, y1, p); }
    public void Arc(float x, float y, float r, float start, float sweep, SKColor k, float w, float blur = 0) { using var p = Line(k, w); Blur(p, blur); C.DrawArc(At(x, y, 2 * r, 2 * r), start, sweep, false, p); }
    public void Icon(string n, float x, float y, float size, SKColor k, float weight = 1.8f) => Icons.Draw(C, n, x, y, size, k, weight);

    static SKPaint Line(SKColor k, float w) => new() { IsAntialias = true, Color = k, Style = SKPaintStyle.Stroke, StrokeWidth = w, StrokeCap = SKStrokeCap.Round, StrokeJoin = SKStrokeJoin.Round };
    static void Blur(SKPaint p, float s) { if (s > 0) p.MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, s); }

    public void Clip(SKRect r, float rad, Action draw)
    {
        C.Save();
        using var rr = new SKRoundRect(r, rad, rad);
        C.ClipRoundRect(rr, SKClipOperation.Intersect, true);
        draw();
        C.Restore();
    }
    public void Path(IEnumerable<SKPoint> pts, SKColor k, float w, float blur = 0, bool close = false, SKShader? fill = null)
    {
#if SKIA3 // the Linux app shares SkiaSharp 3 with its window library
        using var b = new SKPath();
#else
        using var b = new SKPathBuilder();
#endif
        bool first = true;
        foreach (var q in pts) { if (first) b.MoveTo(q); else b.LineTo(q); first = false; }
        if (first) return;
        if (close) b.Close();
#if SKIA3
        var path = b;
#else
        using var path = b.Detach();
#endif
        using var p = Line(k, w);
        Blur(p, blur);
        if (fill != null) { p.Color = SKColors.Black; p.Style = SKPaintStyle.Fill; p.Shader = fill; }
        C.DrawPath(path, p);
        fill?.Dispose();
    }

    /// <summary>Text centred on (x, y); shrinks, then ellipsises, to stay within <paramref name="max"/>.</summary>
    public void Text(string s, float x, float y, float size, SKColor k, Face face = Face.Semi, float max = 0, SKTextAlign align = SKTextAlign.Center, float glow = 0, SKColor glowColor = default)
    {
        if (s.Length == 0) return;
        var runs = Fonts.Split(s, face);
        float Width(float z) => runs.Sum(r => { using var f = Fonts.Make(r.Face, z); return Fonts.Width(r.Text, f); });
        float w = Width(size);
        if (max > 0 && w > max)
        {
            size = Math.Max(size * 0.72f, size * max / w);
            while ((w = Width(size)) > max && s.Length > 2)
            {
                int cut = char.IsLowSurrogate(s[^2]) || s[^1] == '…' && s.Length > 3 && char.IsLowSurrogate(s[^2]) ? 3 : 2;
                s = s[..^Math.Min(cut, s.Length - 1)].TrimEnd() + "…";
                runs = Fonts.Split(s, face);
            }
        }
        float left = align == SKTextAlign.Center ? x - w / 2 : align == SKTextAlign.Right ? x - w : x;
        using var p = new SKPaint { IsAntialias = true, Color = k };
        foreach (var (text, tf) in runs)
        {
            using var f = Fonts.Make(tf, size);
            float cap = f.Metrics.CapHeight > 0 ? f.Metrics.CapHeight : size * 0.7f;
            if (glow > 0) { using var g = new SKPaint { IsAntialias = true, Color = glowColor }; Blur(g, glow); Fonts.Draw(C, text, left, y + cap / 2, f, g); }
            Fonts.Draw(C, text, left, y + cap / 2, f, p);
            left += Fonts.Width(text, f);
        }
    }
}

public enum Face { Light, Regular, Semi, Bold, Mono }

static class Fonts
{
    static readonly Dictionary<Face, SKTypeface> Cache = [];
    static readonly Dictionary<(int, Face), SKTypeface> Fallback = [];
    static readonly Lock Gate = new();

    static SKTypeface Get(Face f)
    {
        if (Cache.TryGetValue(f, out var t)) return t;
        string[] names = f switch
        {
            Face.Mono => ["Cascadia Mono", "Cascadia Code", "Consolas", "Menlo", "Ubuntu Sans Mono", "Ubuntu Mono", "DejaVu Sans Mono"],
            _ => ["Segoe UI Variable Display", "Segoe UI", ".AppleSystemUIFont", "Helvetica Neue", "Ubuntu Sans", "Ubuntu", "Cantarell", "Noto Sans", "Arial", "DejaVu Sans"],
        };
        var w = f switch { Face.Light => SKFontStyleWeight.Light, Face.Semi => SKFontStyleWeight.SemiBold, Face.Bold => SKFontStyleWeight.Bold, _ => SKFontStyleWeight.Normal };
        foreach (var n in names)
        {
            var c = SKFontManager.Default.MatchFamily(n, new SKFontStyle(w, SKFontStyleWidth.Normal, SKFontStyleSlant.Upright));
            if (c != null) return Cache[f] = c;
        }
        return Cache[f] = SKTypeface.Default;
    }
    public static SKFont Make(SKTypeface t, float size) => new(t, size) { Subpixel = true, Edging = SKFontEdging.Antialias, Hinting = SKFontHinting.None };

    static bool Has(SKTypeface t, string s) { using var f = new SKFont(t); return f.ContainsGlyphs(s); }

    /// <summary>Arabic joins its letters and Hindi reorders them: those need a shaping engine.</summary>
    static bool Complex(string s) => s.Any(c => c is >= '\u0590' and <= '\u0DFF');
    public static float Width(string s, SKFont f)
    {
        if (!Complex(s)) return f.MeasureText(s);
        using var h = new SKShaper(f.Typeface);
        return h.Shape(s, f).Width;
    }
    public static void Draw(SKCanvas c, string s, float x, float y, SKFont f, SKPaint p)
    {
        if (!Complex(s)) { c.DrawText(s, x, y, SKTextAlign.Left, f, p); return; }
        using var h = new SKShaper(f.Typeface);
        c.DrawShapedText(h, s, x, y, SKTextAlign.Left, f, p);
    }

    /// <summary>Splits text into runs so Chinese, Arabic or Hindi characters come from a font that has them.</summary>
    public static List<(string Text, SKTypeface Face)> Split(string s, Face face)
    {
        lock (Gate)
        {
            var main = Get(face);
            if (Has(main, s)) return [(s, main)];
            List<(string, SKTypeface)> o = [];
            var sb = new System.Text.StringBuilder();
            SKTypeface? cur = null;
            foreach (var r in s.EnumerateRunes())
            {
                var t = main;
                if (!Has(main, r.ToString()))
                {
                    // Spaces and joiners stay in the current run, otherwise shaping of Arabic and Hindi breaks.
                    if (cur != null && (Has(cur, r.ToString()) || r.Value is 0x200C or 0x200D)) t = cur;
                    else if (!Fallback.TryGetValue((r.Value, face), out t!)) Fallback[(r.Value, face)] = t = SKFontManager.Default.MatchCharacter(main.FamilyName, main.FontStyle, null, r.Value) ?? main;
                }
                else if (cur != null && r.Value == ' ' && Has(cur, " ")) t = cur;
                if (t != cur && sb.Length > 0) { o.Add((sb.ToString(), cur!)); sb.Clear(); }
                cur = t; sb.Append(r.ToString());
            }
            if (sb.Length > 0) o.Add((sb.ToString(), cur!));
            return o;
        }
    }
}
