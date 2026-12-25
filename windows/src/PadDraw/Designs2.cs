using PadCore;
using SkiaSharp;
using static PadDraw.Pen;

namespace PadDraw;

public sealed partial class PadPainter
{
    // ── Terminal: a console window made of characters ──
    void Terminal()
    {
        SKColor k = pal.Pick[0], dim = A(k, 0.5), faint = A(k, 0.18);
        const Face M = PadDraw.Face.Mono;
        p.Fill(pad, 10, B(0.5), 12);
        p.Fill(pad, 10, Hex(0x0B0F0C).WithAlpha(246));
        p.Edge(pad, 10, A(k, 0.35), 1.2f);

        void Frame(Zone z, string title)
        {
            var r = Rect(z, 8);
            p.Edge(r, 2, On(z) ? k : dim, On(z) ? 2.2f : 1.2f);
            using var f = Fonts.Make(Fonts.Split("x", M)[0].Face, 12);
            float w = Math.Min(r.Width - 12, Fonts.Width(title, f) + 10);
            p.Fill(At(r.MidX, r.Top + 0.6f, w, 6), 0, Hex(0x0B0F0C));
            p.Text(title, r.MidX, r.Top + 0.5f, 12, On(z) ? k : A(k, 0.8), M, r.Width - 22);
        }
        foreach (var z in new[] { Zone.Volume, Zone.Brightness })
        {
            if (!Has(z)) continue;
            Frame(z, z == Zone.Volume ? "vol" : "lux");
            var r = Rect(z, 8);
            var fill = pal.Own ? k : pal.Of(z)[0];
            const int rows = 18;
            float t = r.Top + 46, h = (r.Bottom - 42 - t) / rows;
            double v = s.Level(z) ?? 0;
            for (int i = 0; i < rows; i++)
            {
                float y = r.Bottom - 42 - (i + 1) * h;
                double lit = Math.Clamp(v * rows - i, 0, 1);
                for (int j = 0; j < 4; j++) p.Fill(new(r.MidX - 24 + j * 12.3f, y + 1.3f, r.MidX - 24 + j * 12.3f + 11, y + h - 1.3f), 0, lit > 0.5 ? A(fill, On(z) ? 1 : 0.85) : faint);
            }
            p.Text(Percent(s.Level(z)) + "%", r.MidX, r.Top + 25, 16, k, M);
            p.Icon(LevelIcon(z), r.MidX, r.Bottom - 21, 22, k);
        }
        if (Has(Zone.Buttons))
        {
            Frame(Zone.Buttons, "run");
            var r = Rect(Zone.Buttons, 8);
            for (int i = 0; i < 5; i++)
            {
                var c = Cell(Inset(r, 4, 0), i);
                bool hot = s.Highlight == i;
                if (hot) p.Fill(Inset(c, 2, 10), 0, k);
                var ink = hot ? Hex(0x0B0F0C) : k;
                p.Text($"[{i + 1}]", c.MidX - 14, c.MidY - 9, 13, hot ? ink : dim, M);
                FaceIcon(i, c.MidX + 14, c.MidY - 9, 21, ink);
                p.Text(Face(i).Label.ToLowerInvariant(), c.MidX, c.MidY + 16, 11.5f, ink, M, c.Width - 6);
            }
        }
        if (Has(Zone.Seek))
        {
            Frame(Zone.Seek, "seek");
            var r = Rect(Zone.Seek, 8);
            p.Text("<<", r.Left + 28, r.MidY, 20, k, M); p.Text(">>", r.Right - 28, r.MidY, 20, k, M);
            float x = SeekX(r, 68);
            for (float q = r.Left + 58; q < r.Right - 52; q += 11) p.Seg(q, r.MidY, q + 6, r.MidY, dim, 1.6f, false);
            p.Fill(At(x, r.MidY, 24, 24), 0, Hex(0x0B0F0C)); p.Fill(At(x, r.MidY, 12, 24), 0, k);
        }
        if (Has(Zone.Shape)) Frame(Zone.Shape, "~/paddeck");
        if (s.Stroke.Count < 2)
        {
            var r = Rect(Zone.Shape, 8);
            var (icon, num, text, image, ok) = Middle();
            string cursor = s.Time % 1.06 < 0.53 ? "█" : " ";
            float l = r.Left + 18;
            if (num.Length > 0)
            {
                p.Text($"> {text.ToLowerInvariant()}", l, r.Top + 32, 15, dim, M, r.Width - 36, SKTextAlign.Left);
                p.Text(num + "%", r.MidX, r.MidY + 14, 58, k, M);
            }
            else
            {
                p.Text($"> {text.ToLowerInvariant()}{cursor}", l, r.Top + 32, 15, !ok ? Hex(0xFF7B54) : Idle ? dim : k, M, r.Width - 36, SKTextAlign.Left);
                if (icon.Length > 0) p.Icon(icon, r.MidX, r.MidY + 16, 50, !ok ? Hex(0xFF7B54) : Idle ? dim : k, 1.5f);
            }
        }
        Drawing(k, A(k, 0.5), 5);
        if (s.Finger is { } fi && On(Zone.Shape)) { var q = Spot(fi); p.Fill(At(q.X, q.Y, 14, 22), 0, k); }
        // Scan lines, very faint.
        for (float y = 2; y < High; y += 4) p.Fill(new(2, y, Wide - 2, y + 1), 0, B(0.16));
    }

    // ── RGB: a gaming keyboard — dark keycaps over running light ──
    void Rgb()
    {
        SKColor Hue(float x, double lift = 0)
        {
            double q = x / Wide * 0.9 - s.Time * 0.12 + lift;
            q = (q - Math.Floor(q)) * (pal.Rim.Length - 1);
            int i = Math.Min((int)q, pal.Rim.Length - 2);
            return Mix(pal.Rim[i], pal.Rim[i + 1], q - i);
        }
        p.Fill(pad, 20, B(0.5), 12);
        p.Fill(pad, 20, Down(pad, Hex(0x1A1B20), Hex(0x0B0B0E)));
        p.Edge(pad, 20, W(0.10), 1.4f);

        void Cap(SKRect r, bool on, bool down = false)
        {
            var glow = Hue(r.MidX);
            p.Edge(Inset(r, -1), 11, Across(r, Hue(r.Left), Hue(r.MidX), Hue(r.Right)), on ? 8 : 5, on ? 9 : 6, on ? 1 : 0.75);
            p.Fill(r, 10, Hex(0x07070A));
            var top = new SKRect(r.Left + 3, r.Top + (down ? 4 : 2), r.Right - 3, r.Bottom - (down ? 3 : 7));
            p.Fill(top, 8, Down(top, Hex(on ? 0x34363Fu : 0x2A2B32u), Hex(on ? 0x22232Au : 0x191A1Fu)));
            p.Edge(top, 8, on ? A(glow, 0.95) : W(0.10), on ? 1.8f : 1);
        }
        foreach (var z in new[] { Zone.Volume, Zone.Brightness })
        {
            if (!Has(z)) continue;
            var r = Rect(z, 9);
            Cap(r, On(z));
            const int n = 16;
            float t = r.Top + 44, b = r.Bottom - 54, h = (b - t) / n;
            double v = s.Level(z) ?? 0;
            for (int i = 0; i < n; i++)
            {
                double lit = Math.Clamp(v * n - i, 0, 1);
                var q = new SKRect(r.MidX - 19, b - (i + 1) * h + 1.6f, r.MidX + 19, b - i * h - 1.6f);
                var c = Mix(pal.Of(z)[1], pal.Of(z)[0], i / (n - 1.0));
                if (lit > 0.02) p.Fill(q, 2, A(c, 0.55 * lit), 4);
                p.Fill(q, 2, lit > 0.02 ? A(c, 0.25 + 0.75 * lit) : W(0.07));
            }
            p.Text(Percent(s.Level(z)), r.MidX, r.Top + 24, 18, W(1), PadDraw.Face.Bold);
            p.Icon(LevelIcon(z), r.MidX, r.Bottom - 31, 26, W(1));
        }
        if (Has(Zone.Buttons))
        {
            var r = Rect(Zone.Buttons, 9);
            for (int i = 0; i < 5; i++)
            {
                var c = Inset(Cell(r, i), 3.5f, 0);
                c = new(i == 0 ? r.Left : c.Left, c.Top, i == 4 ? r.Right : c.Right, c.Bottom);
                bool hot = s.Highlight == i;
                Cap(c, hot, hot);
                float dy = hot ? 1.5f : -1.5f;
                FaceIcon(i, c.MidX, c.MidY - 9 + dy, 25, hot ? Mix(Hue(c.MidX), SKColors.White, 0.55) : W(1));
                p.Text(Face(i).Label, c.MidX, c.MidY + 17 + dy, 11.5f, W(hot ? 1 : 0.8), max: c.Width - 10);
            }
        }
        if (Has(Zone.Seek))
        {
            var r = Rect(Zone.Seek, 9);
            Cap(r, On(Zone.Seek));
            float y = r.MidY - 2.5f, x = SeekX(r, 72);
            p.Icon("back", r.Left + 34, y, 24, W(1)); p.Icon("forward", r.Right - 34, y, 24, W(1));
            for (int i = 0; i < 25; i++)
            {
                float q = r.Left + 66 + (r.Width - 132) * i / 24;
                double near = Math.Max(0, 1 - Math.Abs(q - x) / 42);
                var c = Mix(pal.Seek[0], pal.Seek[1], i / 24.0);
                if (near > 0) p.Fill(At(q, y, 6, 14 + 10 * (float)near), 3, A(c, near * 0.8), 5);
                p.Fill(At(q, y, 5, 8 + 12 * (float)near), 2.5f, A(c, 0.28 + 0.72 * near));
            }
        }
        if (Has(Zone.Shape)) Cap(Rect(Zone.Shape, 9), On(Zone.Shape));
        Centre(Rect(Zone.Shape, 9), W(1), W(0.7), Hue(Wide / 2, 0.1), PadDraw.Face.Bold);
        Drawing(W(1), Hue(Wide / 2));
        if (On(Zone.Shape)) Glow(Hue(Wide / 2));
    }

    // ── Regulyator: a hi-fi amplifier — two big turning knobs ──
    void Regulyator()
    {
        var acc = pal.Pick[0];
        p.Fill(pad, 24, B(0.5), 12);
        p.Fill(pad, 24, Down(pad, Hex(0x3A3C41), Hex(0x222327), Hex(0x18191C)));
        // Brushed metal.
        p.Clip(pad, 24, () => { for (int i = 0; i < 92; i++) p.Fill(new(0, i * 4, Wide, i * 4 + 1 + i % 3 * 0.5f), 0, W(0.008 + 0.012 * (i * 7 % 5) / 5)); });
        p.Edge(pad, 24, Down(pad, W(0.35), W(0.06)), 1.5f);

        void Sunk(SKRect r, float rad, bool on)
        {
            p.Fill(r, rad, Down(r, B(0.55), B(0.32)));
            p.Edge(r, rad, on ? A(acc, 0.9) : W(0.09), on ? 1.8f : 1);
        }
        foreach (var z in new[] { Zone.Volume, Zone.Brightness })
        {
            if (!Has(z)) continue;
            var r = Rect(z, 8);
            var k = pal.Of(z);
            float x = r.MidX, y = r.MidY - 4, rad = Math.Min(r.Width / 2 - 13, 52);
            double v = s.Level(z) ?? 0;
            const float a0 = 135, span = 270;
            for (int i = 0; i <= 30; i++)
            {
                double a = (a0 + span * i / 30) * Math.PI / 180;
                bool lit = s.Level(z) != null && i / 30.0 <= v + 0.001;
                float c = MathF.Cos((float)a), sn = MathF.Sin((float)a), q = rad + 6, e = rad + (i % 5 == 0 ? 13 : 10.5f);
                p.Seg(x + q * c, y + q * sn, x + e * c, y + e * sn, lit ? Mix(k[1], k[0], i / 30.0) : W(0.2), i % 5 == 0 ? 2.4f : 1.6f);
            }
            if (On(z)) p.Arc(x, y, rad + 9, a0, (float)(span * v), A(acc, 0.8), 9, 7);
            p.Dot(x, y + 7, rad, B(0.65), 9);
            p.Dot(x, y, rad, Down(At(x, y, rad * 2, rad * 2), Hex(0x6B6E76), Hex(0x24262A)));
            // Light on turned aluminium comes from two opposite sides.
            p.Dot(x, y, rad - 5, Sweep(At(x, y, 2, 2), [Hex(0x9A9DA6), Hex(0x3C3E44), Hex(0x8C8F98), Hex(0x35373C), Hex(0x9A9DA6)], 0.12));
            p.Dot(x, y, rad - 13, Down(At(x, y, rad * 2, rad * 2), Hex(0x55585F), Hex(0x2B2D32)));
            double g = (a0 + span * v) * Math.PI / 180;
            float cx = MathF.Cos((float)g), sy = MathF.Sin((float)g);
            p.Seg(x + (rad - 27) * cx, y + (rad - 27) * sy, x + (rad - 8) * cx, y + (rad - 8) * sy, A(k[0], 0.7), 7);
            p.Seg(x + (rad - 27) * cx, y + (rad - 27) * sy, x + (rad - 8) * cx, y + (rad - 8) * sy, Mix(k[0], SKColors.White, 0.35), 3.6f);
            p.Text(Percent(s.Level(z)), x, r.Top + 32, 26, k[0], PadDraw.Face.Semi);
            p.Icon(LevelIcon(z), x, r.Bottom - 48, 27, W(0.92));
            p.Text(Name(z), x, r.Bottom - 19, 12.5f, W(0.6), PadDraw.Face.Regular, r.Width - 6);
        }
        if (Has(Zone.Buttons))
        {
            var r = Rect(Zone.Buttons, 8);
            for (int i = 0; i < 5; i++)
            {
                var c = Cell(r, i);
                bool hot = s.Highlight == i;
                float y = c.Top + 26, q = 22;
                p.Dot(c.MidX, y + 3, q, B(0.6), 4);
                p.Dot(c.MidX, y, q, Down(At(c.MidX, y, 2 * q, 2 * q), hot ? Hex(0x2A2C30) : Hex(0x64676F), hot ? Hex(0x4A4D54) : Hex(0x2C2E33)));
                p.Dot(c.MidX, y, q - 2.5f, hot ? A(acc, 0.28) : Hex(0x34363C));
                p.Ring(c.MidX, y, q - 1, hot ? acc : W(0.12), hot ? 2.2f : 1);
                FaceIcon(i, c.MidX, y, 22, hot ? Mix(acc, SKColors.White, 0.4) : W(0.95));
                p.Text(Face(i).Label, c.MidX, c.Bottom - 5, 10.5f, hot ? acc : W(0.62), PadDraw.Face.Regular, c.Width - 3);
            }
        }
        if (Has(Zone.Seek))
        {
            var r = Rect(Zone.Seek, 8);
            Sunk(r, r.Height / 2, On(Zone.Seek));
            p.Icon("back", r.Left + 28, r.MidY, 22, W(0.9)); p.Icon("forward", r.Right - 28, r.MidY, 22, W(0.9));
            float x = SeekX(r, 70);
            for (float q = r.Left + 54; q <= r.Right - 53; q += 9) p.Seg(q, r.MidY - 4, q, r.MidY + 4, Math.Abs(q - x) < 26 ? A(pal.Seek[0], 1) : W(0.18), 1.5f);
            var f = At(x, r.MidY, 24, r.Height - 14);
            p.Fill(f, 6, B(0.6), 4); p.Fill(f, 6, Down(f, Hex(0x868A93), Hex(0x3B3E44))); p.Seg(x, f.Top + 7, x, f.Bottom - 7, pal.Seek[0], 2.6f);
        }
        if (Has(Zone.Shape)) Sunk(Rect(Zone.Shape, 8), 14, On(Zone.Shape));
        Centre(Rect(Zone.Shape, 8), Mix(acc, SKColors.White, 0.25), W(0.6), acc, PadDraw.Face.Light, glow: 8, glowColor: A(acc, 0.35));
        Drawing(Mix(acc, SKColors.White, 0.5), A(acc, 0.9));
        if (On(Zone.Shape)) Glow(acc);
    }

    // ── Qogoz: the light one — white paper, thin lines, ink ──
    void Qogoz()
    {
        SKColor ink = Hex(0x1B1B1F), soft = Hex(0x6A6B73), line = Hex(0xDFE0E6);
        p.Fill(Inset(pad, 1), 26, B(0.32), 13);
        p.Fill(pad, 24, Down(pad, Hex(0xFFFFFF), Hex(0xF3F4F8)));
        p.Edge(pad, 24, B(0.10), 1.2f);

        foreach (var z in new[] { Zone.Volume, Zone.Brightness })
        {
            if (!Has(z)) continue;
            var r = Rect(z, 11);
            var k = pal.Of(z);
            p.Fill(r, 18, Hex(0xE9EAF0));
            double v = s.Level(z) ?? 0;
            float top = r.Bottom - r.Height * (float)v;
            p.Clip(r, 18, () => p.Fill(new(r.Left, top, r.Right, r.Bottom), 0, Down(r, k)));
            if (On(z)) p.Edge(Inset(r, -3), 21, A(k[1], 0.55), 2.2f);
            p.Text(Percent(s.Level(z)), r.MidX, r.Top + 25, 19, v > 0.9 ? W(1) : ink);
            p.Icon(LevelIcon(z), r.MidX, r.Bottom - 28, 27, v > 0.13 ? W(1) : ink);
        }
        if (Has(Zone.Buttons))
        {
            var r = Rect(Zone.Buttons, 11);
            for (int i = 0; i < 5; i++)
            {
                var c = Inset(Cell(r, i), 2, 0);
                bool hot = s.Highlight == i;
                if (hot) p.Fill(Inset(c, 0, -3), 14, Down(c, pal.Pick));
                FaceIcon(i, c.MidX, c.MidY - 9, 26, hot ? W(1) : ink, 1.6f);
                p.Text(Face(i).Label, c.MidX, c.MidY + 19, 12, hot ? W(1) : soft, PadDraw.Face.Regular, c.Width - 4);
            }
            if (Has(Zone.Shape)) p.Seg(r.Left + 6, r.Bottom + 8, r.Right - 6, r.Bottom + 8, line, 1.4f);
        }
        if (Has(Zone.Seek))
        {
            var r = Rect(Zone.Seek, 11);
            if (Has(Zone.Shape)) p.Seg(r.Left + 6, r.Top - 8, r.Right - 6, r.Top - 8, line, 1.4f);
            p.Icon("back", r.Left + 26, r.MidY, 24, ink); p.Icon("forward", r.Right - 26, r.MidY, 24, ink);
            float x = SeekX(r, 70);
            p.Fill(new(r.Left + 58, r.MidY - 2, r.Right - 58, r.MidY + 2), 2, line);
            p.Dot(x, r.MidY + 2, 13, B(0.25), 4); p.Dot(x, r.MidY, 13, W(1)); p.Ring(x, r.MidY, 12.5f, B(0.08), 1); p.Dot(x, r.MidY, On(Zone.Seek) ? 8 : 5.5f, Down(At(x, r.MidY, 16, 16), pal.Seek));
        }
        Centre(Rect(Zone.Shape, 11), ink, soft, pal.Pick[1], PadDraw.Face.Light, PadDraw.Face.Regular);
        Drawing(pal.Pick[1], default, 5.5f);
        if (On(Zone.Shape) && s.Finger is { } fi) { var q = Spot(fi); p.Dot(q.X, q.Y, 15, A(pal.Pick[0], 0.28)); p.Dot(q.X, q.Y, 7, pal.Pick[1]); }
    }
}
