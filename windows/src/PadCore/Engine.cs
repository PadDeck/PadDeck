namespace PadCore;

public readonly record struct Touch(int Id, Pt Pos, bool IsNew = false);

public enum EventKind { Began, Finger, LevelDelta, LevelSet, Seek, Highlight, Trigger, Stroke, Shape, Ended }

/// <summary><c>Index</c>: seek direction or button number (-1 = none). <c>Shape</c> is null when not recognised.</summary>
public sealed record PadEvent(EventKind Kind, Zone Zone = default, double Value = 0, int Index = -1, Pt Pos = default,
                              IReadOnlyList<Pt>? Stroke = null, PadShape? Shape = null);

/// <summary>Turns touchpad frames into events. Has no OS dependency, so it is fully tested.</summary>
public sealed class PadEngine
{
    public PadLayout Layout = new();
    public int ButtonCount = 5;
    public bool AbsoluteLevels;
    public double Sensitivity = 1;
    public bool IsActive { get; private set; }

    const double SeekStep = 0.07, TapTravel = 0.03, TapTime = 0.5, DeadZone = 0.012, StaleAfter = 0.15;

    sealed class Tracked
    {
        public long Device; public int Id; public Zone Zone;
        public Pt Start, Last; public double AnchorX, StartTime, MaxTravel;
        public bool Moving; public int Highlight = -1;
        public List<Pt> Stroke = [];
    }
    sealed class DeviceState { public HashSet<int> Down = [], Ignored = []; public double Time = -1; }

    readonly Dictionary<long, DeviceState> devices = [];
    Tracked? tracked;

    /// <summary>Fingers already resting on the pad are ignored, otherwise the one moving the pointer would trigger something.</summary>
    public void Activate(double time)
    {
        if (IsActive) return;
        IsActive = true;
        tracked = null;
        foreach (var d in devices.Values) d.Ignored = time - d.Time > StaleAfter ? [] : [.. d.Down];
    }

    /// <summary>The key was released: an unfinished gesture is cancelled.</summary>
    public List<PadEvent> Deactivate()
    {
        IsActive = false;
        var t = tracked; tracked = null;
        return t is null ? [] : [new(EventKind.Ended, t.Zone)];
    }

    public List<PadEvent> Process(long device, IReadOnlyList<Touch> touches, double time)
    {
        if (!devices.TryGetValue(device, out var d)) devices[device] = d = new();
        var ids = touches.Select(t => t.Id).ToHashSet();
        d.Down = ids; d.Time = time;
        d.Ignored.IntersectWith(ids);
        foreach (var t in touches) if (t.IsNew) d.Ignored.Remove(t.Id);
        if (!IsActive) return [];

        if (tracked is { } k)
        {
            if (k.Device != device) return [];
            foreach (var t in touches) if (t.Id == k.Id) return Move(k, t.Pos);
            tracked = null;
            // The remaining fingers must not start a new gesture.
            d.Ignored.UnionWith(ids);
            return Finish(k, time);
        }
        foreach (var t in touches)
        {
            if (d.Ignored.Contains(t.Id)) continue;
            if (Layout.ZoneAt(t.Pos) is { } z) return Begin(device, t, z, time);
            d.Ignored.Add(t.Id);
            return [];
        }
        return [];
    }

    List<PadEvent> Begin(long device, Touch touch, Zone zone, double time)
    {
        var p = touch.Pos;
        var t = new Tracked { Device = device, Id = touch.Id, Zone = zone, Start = p, Last = p, AnchorX = p.X, StartTime = time };
        List<PadEvent> o = [new(EventKind.Began, zone), new(EventKind.Finger, zone, Pos: p)];
        switch (zone)
        {
            case Zone.Buttons: t.Highlight = Button(p); o.Add(new(EventKind.Highlight, zone, Index: t.Highlight)); break;
            case Zone.Volume or Zone.Brightness: if (AbsoluteLevels) o.Add(new(EventKind.LevelSet, zone, Absolute(p))); break;
            case Zone.Shape: t.Stroke.Add(p); o.Add(new(EventKind.Stroke, zone, Stroke: [.. t.Stroke])); break;
        }
        tracked = t;
        return o;
    }

    List<PadEvent> Move(Tracked t, Pt p)
    {
        if (p == t.Last) return [];
        List<PadEvent> o = [new(EventKind.Finger, t.Zone, Pos: p)];
        t.MaxTravel = Math.Max(t.MaxTravel, p.DistanceTo(t.Start));
        switch (t.Zone)
        {
            case Zone.Volume or Zone.Brightness:
                if (AbsoluteLevels) o.Add(new(EventKind.LevelSet, t.Zone, Absolute(p)));
                else if (t.Moving) o.Add(new(EventKind.LevelDelta, t.Zone, (p.Y - t.Last.Y) / Math.Max(0.1, Layout.Rect(t.Zone).H) * Sensitivity));
                else if (Math.Abs(p.Y - t.Start.Y) > DeadZone) t.Moving = true;
                break;
            case Zone.Seek:
                int steps = (int)((p.X - t.AnchorX) / SeekStep);
                t.AnchorX += steps * SeekStep;
                for (int i = 0; i < Math.Abs(steps); i++) o.Add(new(EventKind.Seek, t.Zone, Index: Math.Sign(steps)));
                break;
            case Zone.Buttons:
                int h = Button(p);
                if (h != t.Highlight) { t.Highlight = h; o.Add(new(EventKind.Highlight, t.Zone, Index: h)); }
                break;
            case Zone.Shape:
                if (t.Stroke[^1].DistanceTo(p) > 0.004 && t.Stroke.Count < 4000)
                {
                    t.Stroke.Add(p);
                    o.Add(new(EventKind.Stroke, t.Zone, Stroke: [.. t.Stroke]));
                }
                break;
        }
        t.Last = p;
        return o;
    }

    List<PadEvent> Finish(Tracked t, double time)
    {
        List<PadEvent> o = [];
        switch (t.Zone)
        {
            case Zone.Buttons: if (t.Highlight >= 0) o.Add(new(EventKind.Trigger, t.Zone, Index: t.Highlight)); break;
            case Zone.Seek:
                if (t.MaxTravel < TapTravel && time - t.StartTime < TapTime)
                    o.Add(new(EventKind.Seek, t.Zone, Index: t.Start.X >= Layout.Rect(Zone.Seek).MidX ? 1 : -1));
                break;
            case Zone.Shape:
                // A mere touch is not a shape.
                if (t.MaxTravel > 0.06) o.Add(new(EventKind.Shape, t.Zone, Shape: ShapeRecognizer.Recognize(t.Stroke, Layout.Aspect)));
                break;
        }
        o.Add(new(EventKind.Ended, t.Zone));
        return o;
    }

    /// <summary>Sliding from the button strip towards the middle cancels the choice.</summary>
    int Button(Pt p)
    {
        var r = Layout.Rect(Zone.Buttons);
        if (ButtonCount <= 0 || !(Layout.Flipped ? p.Y <= r.MaxY + 0.08 : p.Y >= r.Y - 0.08)) return -1;
        return Math.Clamp((int)((p.X - r.X) / r.W * ButtonCount), 0, ButtonCount - 1);
    }

    /// <summary>8% margin at both ends so 0 and 100% are easy to reach.</summary>
    double Absolute(Pt p)
    {
        var r = Layout.Rect(Zone.Volume);
        const double m = 0.08;
        return Math.Clamp(((p.Y - r.Y) / r.H - m) / (1 - 2 * m), 0, 1);
    }
}
