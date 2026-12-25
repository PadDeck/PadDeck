namespace PadCore;

public enum PadShape { Circle, Triangle, Square, Check, Caret, Zed, Left, Right, Up, Down }

/// <summary>Recognises single-stroke shapes by comparing them with templates.</summary>
public static class ShapeRecognizer
{
    const int N = 64;
    const double MaxDistance = 0.105, MinLength = 0.22;

    static readonly (PadShape, Pt[])[] Closed = MakeClosed(), Open = MakeOpen();

    static (PadShape, Pt[])[] MakeClosed()
    {
        var circle = Enumerable.Range(0, N).Select(i => { double a = i / (double)N * 2 * Math.PI; return new Pt(Math.Cos(a), Math.Sin(a)); }).ToArray();
        static Pt[] Poly(Pt[] v) => Resample([.. v, v[0]], N + 1)[..N];
        Pt[] tri = [new(0, 1), new(1, -0.73), new(-1, -0.73)];
        return [(PadShape.Circle, Normalize(circle)),
                (PadShape.Square, Normalize(Poly([new(-1, -1), new(1, -1), new(1, 1), new(-1, 1)]))),
                (PadShape.Triangle, Normalize(Poly(tri))),
                (PadShape.Triangle, Normalize(Poly([.. tri.Select(p => new Pt(p.X, -p.Y))])))];
    }
    static (PadShape, Pt[])[] MakeOpen()
    {
        Pt[] v = [new(-1, 1), new(0, -1), new(1, 1)], tick = [new(-1, 0), new(-0.4, -1), new(1, 1)], z = [new(-1, 1), new(1, 1), new(-1, -1), new(1, -1)];
        return [(PadShape.Check, Normalize(Resample(v, N))), (PadShape.Check, Normalize(Resample(tick, N))),
                (PadShape.Caret, Normalize(Resample([.. v.Select(p => new Pt(p.X, -p.Y))], N))), (PadShape.Zed, Normalize(Resample(z, N)))];
    }

    public static PadShape? Recognize(IReadOnlyList<Pt> raw, double aspect)
    {
        if (raw.Count < 2) return null;
        var pts = raw.Select(p => new Pt(p.X * aspect, p.Y)).ToArray();
        double len = Length(pts);
        if (len < MinLength) return null;
        Pt a = pts[0], b = pts[^1];
        if (IsStraight(pts)) return Line(a, b);

        var bas = Resample(pts, N);
        bool closed = a.DistanceTo(b) < 0.22 * len;
        PadShape shape = default;
        double best = double.PositiveInfinity;
        for (int deg = -20; deg <= 20; deg += 10)
        {
            var c = Normalize(Rotate(bas, deg * Math.PI / 180));
            var rev = c.Reverse().ToArray();
            foreach (var (s, t) in closed ? Closed : Open)
            {
                double d = closed ? CyclicDistance(c, rev, t) : Math.Min(Mean(c, t), Mean(rev, t));
                if (d < best) (shape, best) = (s, d);
            }
        }
        if (best >= MaxDistance) return null;
        // Circle and square templates are close: corners tell them apart.
        if (shape is PadShape.Circle or PadShape.Square) return CornerRatio(bas) > 1.17 ? PadShape.Square : PadShape.Circle;
        return shape;
    }

    static bool IsStraight(Pt[] p)
    {
        Pt a = p[0], b = p[^1];
        double c = a.DistanceTo(b);
        if (c < MinLength) return false;
        double ux = (b.X - a.X) / c, uy = (b.Y - a.Y) / c;
        return p.All(q =>
        {
            double dx = q.X - a.X, dy = q.Y - a.Y, along = dx * ux + dy * uy;
            return Math.Abs(dx * uy - dy * ux) < 0.12 * c && along > -0.08 * c && along < 1.08 * c;
        });
    }

    /// <summary>Spread of radii after whitening the ellipse into a circle: circle ~1, square ~1.35.</summary>
    static double CornerRatio(Pt[] p)
    {
        double mx = p.Average(q => q.X), my = p.Average(q => q.Y), xx = 0, yy = 0, xy = 0;
        foreach (var q in p) { xx += (q.X - mx) * (q.X - mx); yy += (q.Y - my) * (q.Y - my); xy += (q.X - mx) * (q.Y - my); }
        double det = xx * yy - xy * xy;
        if (det <= 1e-12) return double.PositiveInfinity;
        var r = p.Select(q => { double x = q.X - mx, y = q.Y - my; return Math.Sqrt((yy * x * x - 2 * xy * x * y + xx * y * y) / det); }).Order().ToArray();
        return r[(int)(p.Length * 0.9)] / Math.Max(r[(int)(p.Length * 0.1)], 1e-9);
    }

    static PadShape? Line(Pt a, Pt b)
    {
        double dx = b.X - a.X, dy = b.Y - a.Y;
        const double ratio = 0.47; // ~25 degrees
        if (Math.Abs(dy) < Math.Abs(dx) * ratio) return dx > 0 ? PadShape.Right : PadShape.Left;
        if (Math.Abs(dx) < Math.Abs(dy) * ratio) return dy > 0 ? PadShape.Up : PadShape.Down;
        return null;
    }

    static double Length(IReadOnlyList<Pt> p) { double s = 0; for (int i = 1; i < p.Count; i++) s += p[i - 1].DistanceTo(p[i]); return s; }

    public static Pt[] Resample(IReadOnlyList<Pt> p, int count)
    {
        double total = Length(p);
        if (total <= 0 || p.Count < 2) return Enumerable.Repeat(p[0], count).ToArray();
        var o = new Pt[count];
        o[0] = p[0];
        int seg = 1;
        double walked = 0;
        for (int i = 1; i < count; i++)
        {
            double target = total * i / (count - 1);
            while (seg < p.Count - 1 && walked + p[seg - 1].DistanceTo(p[seg]) < target) { walked += p[seg - 1].DistanceTo(p[seg]); seg++; }
            double d = p[seg - 1].DistanceTo(p[seg]), f = d > 0 ? Math.Min(1, (target - walked) / d) : 0;
            o[i] = new(p[seg - 1].X + (p[seg].X - p[seg - 1].X) * f, p[seg - 1].Y + (p[seg].Y - p[seg - 1].Y) * f);
        }
        return o;
    }

    public static Pt[] Rotate(IReadOnlyList<Pt> p, double a)
    {
        double c = Math.Cos(a), s = Math.Sin(a);
        return p.Select(q => new Pt(q.X * c - q.Y * s, q.X * s + q.Y * c)).ToArray();
    }

    /// <summary>Fits into a 1x1 box; very elongated shapes keep their proportions.</summary>
    static Pt[] Normalize(IReadOnlyList<Pt> p)
    {
        double x0 = p.Min(q => q.X), x1 = p.Max(q => q.X), y0 = p.Min(q => q.Y), y1 = p.Max(q => q.Y);
        double w = Math.Max(x1 - x0, 1e-9), h = Math.Max(y1 - y0, 1e-9);
        if (Math.Min(w, h) / Math.Max(w, h) < 0.35) w = h = Math.Max(w, h);
        double cx = (x0 + x1) / 2, cy = (y0 + y1) / 2;
        return p.Select(q => new Pt((q.X - cx) / w, (q.Y - cy) / h)).ToArray();
    }

    static double Mean(Pt[] a, Pt[] b) { double s = 0; for (int i = 0; i < a.Length; i++) s += a[i].DistanceTo(b[i]); return s / a.Length; }

    static double CyclicDistance(Pt[] c, Pt[] rev, Pt[] t)
    {
        double best = double.PositiveInfinity;
        for (int shift = 0; shift < N; shift += 2)
        {
            double d1 = 0, d2 = 0;
            for (int i = 0; i < N; i++) { var q = t[(i + shift) % N]; d1 += c[i].DistanceTo(q); d2 += rev[i].DistanceTo(q); }
            best = Math.Min(best, Math.Min(d1, d2));
        }
        return best / N;
    }
}
