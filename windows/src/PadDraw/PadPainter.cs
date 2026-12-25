using PadCore;
using SkiaSharp;

namespace PadDraw;

/// <summary>Draws the panel in any of the designs. Everything is laid out on a 600-unit wide pad.</summary>
public sealed partial class PadPainter
{
    public const float Wide = 600, High = Wide / 1.625f;

    readonly Pen p;
    readonly PadState s;
    readonly Palette pal;
    readonly SKRect pad = new(0, 0, Wide, High);

    PadPainter(SKCanvas c, PadState state) { p = new(c); s = state; pal = Palette.For(state.Color, state.Style); }

    /// <param name="area">Where the pad goes on the canvas, in pixels.</param>
    public static void Draw(SKCanvas c, SKRect area, PadState s)
    {
        c.Save();
        c.Translate(area.Left, area.Top);
        c.Scale(area.Width / Wide);
        new PadPainter(c, s).Draw();
        c.Restore();
    }

    void Draw()
    {
        switch (s.Style)
        {
            case PadStyle.Fluent: Fluent(); break;
            case PadStyle.Tomchi: Tomchi(); break;
            case PadStyle.Plitka: Plitka(); break;
            case PadStyle.Terminal: Terminal(); break;
            case PadStyle.Rgb: Rgb(); break;
            case PadStyle.Regulyator: Regulyator(); break;
            case PadStyle.Qogoz: Qogoz(); break;
        }
    }

    // ── Shared pieces ──────────────────────────────────────────────

    bool Has(Zone z) => s.Layout.Enabled.Contains(z);
    bool On(Zone z) => s.Active == z;
    SKRect Rect(Zone z, float inset = 4)
    {
        var r = s.Layout.Rect(z);
        return Pen.Inset(new((float)r.X * Wide, (float)(1 - r.MaxY) * High, (float)r.MaxX * Wide, (float)(1 - r.Y) * High), inset);
    }
    SKRect Cell(SKRect r, int i, float gap = 0) { float w = r.Width / 5; return Pen.Inset(new(r.Left + i * w, r.Top, r.Left + (i + 1) * w, r.Bottom), gap / 2, 0); }
    ButtonFace Face(int i) => i < s.Buttons.Length ? s.Buttons[i] : new("none", "");
    SKPoint Spot(Pt q) => new((float)q.X * Wide, (float)(1 - q.Y) * High);
    static string Percent(double? v) => v is { } x ? ((int)Math.Round(x * 100)).ToString() : "–";
    string LevelIcon(Zone z) => z == Zone.Volume ? Icons.Volume(s.Volume ?? 0.5) : "sun";
    string Name(Zone z) => z == Zone.Volume ? s.VolumeText : s.BrightnessText;

    void Backdrop(SKRect r, float rad)
    {
        if (s.Backdrop is { } b) p.Clip(r, rad, () => { using var q = new SKPaint(); p.C.DrawImage(b, pad, new SKSamplingOptions(SKFilterMode.Linear), q); });
    }
    /// <summary>The app's own icon when there is one, a line icon otherwise.</summary>
    void FaceIcon(int i, float x, float y, float size, SKColor k, float weight = 1.8f)
    {
        var f = Face(i);
        if (f.Image is { } im) { using var q = new SKPaint { IsAntialias = true }; p.C.DrawImage(im, Pen.At(x, y, size * 1.12f, size * 1.12f), new SKSamplingOptions(SKCubicResampler.Mitchell), q); }
        else p.Icon(f.Icon, x, y, size, k, weight);
    }

    /// <summary>What the middle shows: a big number, the chosen button, the skip direction or a message.</summary>
    (string Icon, string Big, string Small, SKImage? Image, bool Ok) Middle() => s.Content.Kind switch
    {
        ContentKind.Level => ("", Percent(s.Content.Value), Name(s.Content.Zone), null, true),
        ContentKind.Buttons when s.Content.Index >= 0 => (Face(s.Content.Index).Icon, "", Face(s.Content.Index).Label, Face(s.Content.Index).Image, true),
        ContentKind.Seek => (s.Content.Index > 0 ? "forward" : "back", "", s.Content.Index > 0 ? s.ForwardText : s.BackText, null, true),
        ContentKind.Message => (s.Content.Icon, "", s.Content.Text, null, s.Content.Ok),
        _ => Has(Zone.Shape) ? ("scribble", "", s.DrawHint, null, true) : ("", "", "", null, true),
    };
    bool Idle => s.Content.Kind == ContentKind.None || s.Content is { Kind: ContentKind.Buttons, Index: < 0 };

    void Centre(SKRect r, SKColor ink, SKColor soft, SKColor accent, Face big = PadDraw.Face.Semi, Face small = PadDraw.Face.Semi, float glow = 0, SKColor glowColor = default)
    {
        if (s.Stroke.Count > 1) return;
        var (icon, num, text, image, ok) = Middle();
        float x = r.MidX, y = r.MidY, w = r.Width - 28;
        if (num.Length > 0)
        {
            p.Text(num, x, y - 13, 62, ink, big, w, glow: glow, glowColor: glowColor);
            p.Text(text, x, y + 38, 17, soft, small, w, glow: glow / 2, glowColor: glowColor);
            return;
        }
        bool idle = Idle;
        if (image != null) { using var q = new SKPaint(); p.C.DrawImage(image, Pen.At(x, y - 16, 46, 46), new SKSamplingOptions(SKCubicResampler.Mitchell), q); }
        else if (icon.Length > 0) p.Icon(icon, x, y - 16, idle ? 34 : 44, !ok ? Pen.Hex(0xFF9F2E) : idle ? soft : accent, idle ? 1.4f : 1.9f);
        p.Text(text, x, y + (idle ? 20 : 28), idle ? 14 : 18, idle ? soft : ink, small, w, glow: glow / 2, glowColor: glowColor);
    }

    void Drawing(SKColor core, SKColor glow, float w = 6)
    {
        if (s.Stroke.Count < 2) return;
        var pts = s.Stroke.Select(Spot).ToArray();
        if (glow.Alpha > 0) p.Path(pts, glow, w * 1.8f, 7);
        p.Path(pts, core, w);
    }
    void Glow(SKColor k, double strength = 1)
    {
        if (s.Finger is not { } f) return;
        var q = Spot(f);
        // A chosen button lights up by itself; do not cover its icon.
        if (s.Active == Zone.Buttons) strength *= 0.35;
        p.Dot(q.X, q.Y, 30, SKShader.CreateRadialGradient(q, 30, [Pen.W(0.95 * strength), Pen.A(k, 0.7 * strength), Pen.A(k, 0)], [0, 0.35f, 1], SKShaderTileMode.Clamp));
    }

    /// <summary>Where the knob of the video strip sits: under the finger, otherwise in the middle.</summary>
    float SeekX(SKRect r, float margin) => Math.Clamp(On(Zone.Seek) && s.Finger is { } f ? (float)f.X * Wide : r.MidX, r.Left + margin, r.Right - margin);
}
