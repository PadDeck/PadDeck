using PadCore;
using SkiaSharp;
using static PadDraw.Pen;

namespace PadDraw;

public sealed partial class PadPainter
{
    // ── Fluent: Windows 11 quick settings — one acrylic card, thin sliders, toggle tiles ──
    void Fluent()
    {
        var acc = pal.Pick[0];
        SKColor ink = W(1), soft = W(0.62), on = pal.Light ? B(0.9) : B(0.85);
        p.Fill(Inset(pad, 1), 18, B(0.45), 14);
        Backdrop(pad, 16);
        p.Fill(pad, 16, Hex(0x242424).WithAlpha(s.Backdrop != null ? (byte)205 : (byte)246));
        p.Edge(pad, 16, W(0.13), 1.2f);

        void Card(Zone z)
        {
            var r = Rect(z, 6);
            p.Fill(r, 9, W(On(z) ? 0.095 : 0.05));
            p.Edge(r, 9, On(z) ? A(acc, 0.75) : W(0.075), On(z) ? 1.6f : 1);
        }
        foreach (var z in new[] { Zone.Volume, Zone.Brightness })
        {
            if (!Has(z)) continue;
            Card(z);
            var r = Rect(z, 6);
            var fill = pal.Of(z)[0];
            float x = r.MidX, t = r.Top + 50, b = r.Bottom - 54;
            double? v = s.Level(z);
            p.Text(Percent(v), x, r.Top + 23, 16, ink);
            p.Icon(LevelIcon(z), x, r.Bottom - 25, 23, ink);
            p.Fill(At(x, (t + b) / 2, 5, b - t), 2.5f, W(0.36));
            if (v is not { } q) continue;
            float y = b - (float)q * (b - t);
            p.Fill(new(x - 2.5f, y, x + 2.5f, b), 2.5f, fill);
            p.Dot(x, y + 1.5f, 13, B(0.35), 3);
            p.Dot(x, y, 12.5f, Hex(0x454545));
            p.Ring(x, y, 12.5f, W(0.12), 1);
            p.Dot(x, y, On(z) ? 8.2f : 6.4f, fill);
        }
        if (Has(Zone.Buttons))
        {
            var r = Rect(Zone.Buttons, 6);
            for (int i = 0; i < 5; i++)
            {
                var c = Cell(r, i, 6);
                c = new(i == 0 ? r.Left : c.Left, c.Top, i == 4 ? r.Right : c.Right, c.Bottom);
                var tile = new SKRect(c.Left, c.Top, c.Right, c.Bottom - 21);
                bool hot = s.Highlight == i;
                p.Fill(tile, 7, hot ? acc : W(0.075));
                p.Edge(tile, 7, hot ? W(0.2) : W(0.08), 1);
                FaceIcon(i, tile.MidX, tile.MidY, 25, hot ? on : ink);
                p.Text(Face(i).Label, c.MidX, c.Bottom - 8, 12, hot ? ink : soft, PadDraw.Face.Regular, c.Width + 2);
            }
        }
        if (Has(Zone.Seek))
        {
            Card(Zone.Seek);
            var r = Rect(Zone.Seek, 6);
            var k = pal.Seek[0];
            p.Icon("back", r.Left + 28, r.MidY, 24, ink);
            p.Icon("forward", r.Right - 28, r.MidY, 24, ink);
            float l = r.Left + 62, e = r.Right - 62, x = SeekX(r, 74);
            p.Fill(new(l, r.MidY - 2.5f, e, r.MidY + 2.5f), 2.5f, W(0.36));
            p.Fill(new(l, r.MidY - 2.5f, x, r.MidY + 2.5f), 2.5f, k);
            p.Dot(x, r.MidY, 12.5f, Hex(0x454545)); p.Ring(x, r.MidY, 12.5f, W(0.12), 1); p.Dot(x, r.MidY, On(Zone.Seek) ? 8.2f : 6.4f, k);
        }
        if (Has(Zone.Shape)) Card(Zone.Shape);
        Centre(Rect(Zone.Shape, 6), ink, soft, acc);
        Drawing(W(1), A(acc, 0.8));
        if (On(Zone.Shape)) Glow(acc);
    }

    // ── Tomchi: our own look — glass capsules filled with moving water ──
    void Tomchi()
    {
        float R(Zone z) => z is Zone.Volume or Zone.Brightness ? 40 : 30;
        foreach (var z in new[] { Zone.Shape, Zone.Seek, Zone.Buttons, Zone.Brightness, Zone.Volume })
        {
            if (!Has(z)) continue;
            var r = Rect(z);
            p.Fill(Inset(r, 2), R(z), B(0.35), 9);
            Backdrop(r, R(z));
            p.Fill(r, R(z), Hex(0x0E1220).WithAlpha(s.Backdrop != null ? (byte)130 : (byte)225));
            p.Fill(r, R(z), Down(r, W(0.10), W(0.0), W(0.03)));
        }
        foreach (var z in new[] { Zone.Volume, Zone.Brightness })
        {
            if (!Has(z)) continue;
            var r = Rect(z);
            var k = pal.Of(z);
            double v = s.Level(z) ?? 0;
            p.Clip(r, R(z), () =>
            {
                if (v <= 0) return;
                double amp = 7 * Math.Min(1, 12 * Math.Min(v, 1 - v));
                float top = r.Bottom - r.Height * (float)v;
                IEnumerable<SKPoint> Wave(double ph, double lift) => Enumerable.Range(0, 33).Select(i => new SKPoint(r.Left + r.Width * i / 32, top + (float)(amp * Math.Sin(i / 32.0 * 6.6 + ph) - lift)));
                SKPoint[] foot = [new(r.Right, r.Bottom), new(r.Left, r.Bottom)];
                p.Path([.. Wave(-s.Time * 2.3 + 2, 5), .. foot], default, 0, close: true, fill: Down(r, A(k[0], 0.4), A(k[1], 0.4)));
                p.Path([.. Wave(s.Time * 3.2, 0), .. foot], default, 0, close: true, fill: Down(new(r.Left, top, r.Right, r.Bottom), A(k[0], On(z) ? 1 : 0.88), A(k[1], On(z) ? 1 : 0.88)));
                p.Path(Wave(s.Time * 3.2, 0), W(0.6), 1.6f);
                // Bubbles rise while the slider is being moved.
                if (On(z)) for (int i = 0; i < 7; i++)
                {
                    double q = (s.Time * (0.35 + i * 0.05) + i * 0.37) % 1;
                    float y = r.Bottom - (float)(q * (r.Bottom - top));
                    p.Dot(r.Left + r.Width * (0.2f + 0.6f * (i * 0.37f % 1)) + 4 * MathF.Sin((float)s.Time * 3 + i), y, 1.6f + i % 3, W(0.45 * (1 - q)));
                }
            });
            var ink = pal.Light && v > 0.9 ? B(0.85) : W(1);
            p.Text(Percent(s.Level(z)), r.MidX, r.Top + 30, 20, ink, PadDraw.Face.Bold);
            p.Icon(LevelIcon(z), r.MidX, r.Bottom - 34, 32, pal.Light && v > 0.14 ? B(0.85) : W(1));
        }
        if (Has(Zone.Buttons))
        {
            var r = Rect(Zone.Buttons);
            for (int i = 0; i < 5; i++)
            {
                var c = Cell(Inset(r, 8, 0), i);
                bool hot = s.Highlight == i;
                if (hot) { p.Fill(Inset(c, 3, 6), 24, A(pal.Pick[1], 0.7), 9); p.Fill(Inset(c, 3, 6), 24, Down(c, pal.Pick)); }
                FaceIcon(i, c.MidX, c.MidY - 9, 27, hot && pal.Light ? B(0.85) : W(1));
                p.Text(Face(i).Label, c.MidX, c.MidY + 20, 12.5f, hot && pal.Light ? B(0.85) : W(0.95), max: c.Width - 6);
            }
        }
        if (Has(Zone.Seek))
        {
            var r = Rect(Zone.Seek);
            p.Icon("back", r.Left + 36, r.MidY, 27, W(1)); p.Icon("forward", r.Right - 36, r.MidY, 27, W(1));
            float x = SeekX(r, 72);
            p.Dot(x, r.MidY, 23, A(pal.Seek[0], 0.45), 8);
            p.Dot(x, r.MidY, 18, Down(At(x, r.MidY, 36, 36), pal.Seek));
            p.Dot(x - 5, r.MidY - 6, 4.5f, W(0.55), 2);
        }
        Centre(Rect(Zone.Shape), W(1), W(0.78), pal.Seek[0], PadDraw.Face.Bold);
        foreach (var z in Enum.GetValues<Zone>())
        {
            if (!Has(z)) continue;
            var r = Rect(z);
            if (On(z)) p.Edge(r, R(z), Sweep(r, pal.Rim, s.Time * 0.25), 6, 6, 0.8);
            p.Edge(r, R(z), Sweep(r, pal.Rim, s.Time * 0.05), On(z) ? 2.6f : 1.5f, 0, On(z) ? 1 : 0.6);
        }
        Drawing(W(1), A(pal.Pick[0], 0.9));
        if (s.Active != Zone.Seek) Glow(s.Active is { } a ? pal.Of(a)[0] : pal.Pick[0]);
    }

    // ── Plitka: Windows 8 — flat square tiles, thin huge numbers, no shadows ──
    void Plitka()
    {
        uint[] own = [0xA200FF, 0xE51400, 0x339933, 0xD80073, 0x2D89EF];
        SKColor Flat(Zone z) => pal.Own ? pal.Of(z)[0] : Mix(pal.Of(z)[0], pal.Of(z)[1], 0.55);
        SKColor Tile(int i) => pal.Own ? Hex(own[i]) : Mix(pal.Pick[0], pal.Pick[1], 0.25 + 0.17 * i);
        var ink = pal.Light ? B(0.88) : W(1);
        void Tag(string t, SKRect r, SKColor k) => p.Text(t, r.Left + 10, r.Bottom - 13, 12.5f, k, PadDraw.Face.Regular, r.Width - 18, SKTextAlign.Left);

        foreach (var z in new[] { Zone.Volume, Zone.Brightness })
        {
            if (!Has(z)) continue;
            var r = Rect(z, 3);
            var k = Flat(z);
            p.Fill(r, 0, Mix(k, SKColors.Black, 0.62));
            double v = s.Level(z) ?? 0;
            p.Fill(new(r.Left, r.Bottom - r.Height * (float)v, r.Right, r.Bottom), 0, k);
            p.Text(Percent(s.Level(z)), r.MidX, r.Top + 34, 38, v > 0.88 ? ink : W(1), PadDraw.Face.Light, r.Width - 8);
            p.Icon(LevelIcon(z), r.MidX, r.Bottom - 48, 38, v > 0.24 ? ink : W(1), 1.5f);
            Tag(Name(z), r, v > 0.06 ? ink : W(1));
            if (On(z)) p.Edge(r, 0, W(1), 3);
        }
        if (Has(Zone.Buttons)) for (int i = 0; i < 5; i++)
        {
            var f = s.Layout.Rect(Zone.Buttons);
            var r = Inset(Cell(new((float)f.X * Wide, (float)(1 - f.MaxY) * High, (float)f.MaxX * Wide, (float)(1 - f.Y) * High), i), 3);
            bool hot = s.Highlight == i;
            if (hot) r = Inset(r, 2.5f); // pressed tiles tilt inwards
            p.Fill(r, 0, hot ? Mix(Tile(i), SKColors.White, 0.22) : Tile(i));
            FaceIcon(i, r.MidX, r.MidY - 9, 35, ink, 1.5f);
            Tag(Face(i).Label, r, ink);
            if (hot) p.Edge(r, 0, W(1), 3);
        }
        if (Has(Zone.Seek))
        {
            var r = Rect(Zone.Seek, 3);
            float half = r.MidX, x = SeekX(r, 0);
            var k = Flat(Zone.Seek);
            p.Fill(new(r.Left, r.Top, half - 3, r.Bottom), 0, On(Zone.Seek) && x < half ? Mix(k, SKColors.White, 0.25) : k);
            p.Fill(new(half + 3, r.Top, r.Right, r.Bottom), 0, On(Zone.Seek) && x >= half ? Mix(k, SKColors.White, 0.25) : k);
            p.Icon("back", (r.Left + half) / 2, r.MidY - 6, 34, ink); p.Icon("forward", (half + r.Right) / 2, r.MidY - 6, 34, ink);
            Tag(s.BackText, new(r.Left, r.Top, half - 3, r.Bottom), ink); Tag(s.ForwardText, new(half + 3, r.Top, r.Right, r.Bottom), ink);
            if (On(Zone.Seek)) p.Fill(new(x - 3, r.Top, x + 3, r.Bottom), 0, W(1));
        }
        if (Has(Zone.Shape) || !Idle)
        {
            var r = Rect(Zone.Shape, 3);
            p.Fill(r, 0, Hex(0x1D1D1D));
            if (On(Zone.Shape)) p.Edge(r, 0, W(1), 3);
            Centre(r, W(1), W(0.6), W(1), PadDraw.Face.Light, PadDraw.Face.Regular);
        }
        Drawing(W(1), default, 7);
        if (On(Zone.Shape) && s.Finger is { } fi) { var q = Spot(fi); p.Fill(At(q.X, q.Y, 22, 22), 0, pal.Pick[0]); }
    }
}
