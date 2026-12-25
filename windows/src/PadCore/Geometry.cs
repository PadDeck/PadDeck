namespace PadCore;

/// <summary>Touchpad point: 0..1, y grows upwards.</summary>
public readonly record struct Pt(double X, double Y)
{
    public double DistanceTo(Pt o) => Math.Sqrt((X - o.X) * (X - o.X) + (Y - o.Y) * (Y - o.Y));
}

/// <summary>Normalised rectangle, origin at the bottom left.</summary>
public readonly record struct Box(double X, double Y, double W, double H)
{
    public double MaxX => X + W;
    public double MaxY => Y + H;
    public double MidX => X + W / 2;
    public double MidY => Y + H / 2;
    public bool Contains(Pt p) => p.X >= X && p.X <= MaxX && p.Y >= Y && p.Y <= MaxY;
}

public enum Zone { Volume, Brightness, Seek, Buttons, Shape }

public sealed record PadLayout
{
    public double Side { get; init; } = 0.155;
    public double Top { get; init; } = 0.22;
    public double Bottom { get; init; } = 0.20;
    /// <summary>Buttons at the bottom, video strip on top.</summary>
    public bool Flipped { get; init; }
    /// <summary>Buttons span the full width and the sliders start below them.</summary>
    public bool WideButtons { get; init; }
    public double Aspect { get; init; } = 1.625;
    public IReadOnlySet<Zone> Enabled { get; init; } = AllZones;

    public static readonly IReadOnlySet<Zone> AllZones = new HashSet<Zone>(Enum.GetValues<Zone>());
    static readonly Zone[] SidesFirst = [Zone.Volume, Zone.Brightness, Zone.Buttons, Zone.Seek, Zone.Shape];
    static readonly Zone[] ButtonsFirst = [Zone.Buttons, Zone.Volume, Zone.Brightness, Zone.Seek, Zone.Shape];

    public Box Rect(Zone z)
    {
        double bri = Enabled.Contains(Zone.Brightness) ? Side : 0, vol = Enabled.Contains(Zone.Volume) ? Side : 0;
        double l = bri, w = 1 - bri - vol;
        var (upper, lower) = Flipped ? (Zone.Seek, Zone.Buttons) : (Zone.Buttons, Zone.Seek);
        double Size(Zone q) => q == Zone.Buttons ? Top : Bottom;
        double t = Enabled.Contains(upper) ? Size(upper) : 0, b = Enabled.Contains(lower) ? Size(lower) : 0;
        double cut = WideButtons && Enabled.Contains(Zone.Buttons) ? Top : 0, y0 = Flipped ? cut : 0;
        switch (z)
        {
            case Zone.Volume: return new(1 - Side, y0, Side, 1 - cut);
            case Zone.Brightness: return new(0, y0, Side, 1 - cut);
            case Zone.Buttons when WideButtons: return new(0, Flipped ? 0 : 1 - Top, 1, Top);
            case Zone.Buttons or Zone.Seek:
                double h = Size(z);
                return new(l, z == upper ? 1 - h : 0, w, h);
            default: return new(l, b, w, 1 - t - b);
        }
    }

    /// <summary>A point slightly outside the pad still belongs to the nearest zone.</summary>
    public Zone? ZoneAt(Pt p)
    {
        var q = new Pt(Math.Clamp(p.X, 0, 1), Math.Clamp(p.Y, 0, 1));
        foreach (var z in WideButtons ? ButtonsFirst : SidesFirst)
            if (Enabled.Contains(z) && Rect(z).Contains(q)) return z;
        return null;
    }
}
