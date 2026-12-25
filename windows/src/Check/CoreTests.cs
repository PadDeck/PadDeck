using PadCore;
using static Check.T;

namespace Check;

static class H
{
    public static PadEngine Engine(Action<PadEngine>? f = null) { var e = new PadEngine(); f?.Invoke(e); e.Activate(0); return e; }
    public static List<PadEvent> Drag(PadEngine e, IReadOnlyList<Pt> pts, int id = 1, double dt = 0.01, bool lift = true)
    {
        List<PadEvent> o = [];
        double t = 1;
        for (int i = 0; i < pts.Count; i++, t += dt) o.AddRange(e.Process(0, [new(id, pts[i], i == 0)], t));
        if (lift) o.AddRange(e.Process(0, [], t));
        return o;
    }
    public static Pt[] Line(double x0, double y0, double x1, double y1, int n = 40) =>
        Enumerable.Range(0, n + 1).Select(i => new Pt(x0 + (x1 - x0) * i / n, y0 + (y1 - y0) * i / n)).ToArray();
    public static double Total(List<PadEvent> e) => e.Where(x => x.Kind == EventKind.LevelDelta).Sum(x => x.Value);
    public static int[] Of(List<PadEvent> e, EventKind k) => e.Where(x => x.Kind == k).Select(x => x.Index).ToArray();
}

static class ZoneTests
{
    public static void Zones()
    {
        var l = new PadLayout();
        Ok(l.ZoneAt(new(0.95, 0.5)) == Zone.Volume);
        Ok(l.ZoneAt(new(0.05, 0.5)) == Zone.Brightness);
        Ok(l.ZoneAt(new(0.5, 0.1)) == Zone.Seek);
        Ok(l.ZoneAt(new(0.5, 0.95)) == Zone.Buttons);
        Ok(l.ZoneAt(new(0.99, 0.95)) == Zone.Volume && l.ZoneAt(new(0.01, 0.99)) == Zone.Brightness);
        Ok(l.ZoneAt(new(0.5, 0.5)) == Zone.Shape);
    }
    /// <summary>What is drawn and what the finger hits must always agree.</summary>
    public static void RectsMatchHitTest()
    {
        for (int v = 0; v < 8; v++) for (int mask = 0; mask < 32; mask++)
        {
            var l = new PadLayout { Flipped = (v & 2) != 0, WideButtons = (v & 4) != 0, Enabled = Enum.GetValues<Zone>().Where((_, i) => (mask >> i & 1) != 0).ToHashSet() };
            if (v == 3) l = l with { Side = 0.235, Top = 0.3 };
            for (int i = 0; i < 50; i++) for (int j = 0; j < 50; j++)
            {
                var p = new Pt((i + 0.37) / 50, (j + 0.37) / 50) /* never exactly on a shared edge */;
                var hits = l.Enabled.Where(z => l.Rect(z).Contains(p)).ToArray();
                Ok(hits.Length <= 1);
                Ok((hits.Length == 0 ? null : hits[0]) == l.ZoneAt(p));
            }
        }
    }
}

static class EngineTests
{
    public static void VolumeUpAndDown()
    {
        var e = H.Engine();
        double up = H.Total(H.Drag(e, H.Line(0.95, 0.1, 0.95, 0.7)));
        Ok(up > 0.52 && up < 0.62);
        Ok(H.Total(H.Drag(e, H.Line(0.95, 0.7, 0.95, 0.1))) < -0.52);
    }
    public static void TapDoesNotChangeLevel() => Ok(H.Total(H.Drag(H.Engine(), [new(0.95, 0.5), new(0.951, 0.505), new(0.95, 0.5)])) == 0);
    public static void VolumeStaysCapturedOutsideZone()
    {
        var ev = H.Drag(H.Engine(), H.Line(0.95, 0.3, 0.4, 0.9));
        Ok(H.Of(ev, EventKind.Trigger).Length == 0 && H.Total(ev) > 0.5);
        Ok(ev[^1] == new PadEvent(EventKind.Ended, Zone.Volume));
    }
    public static void Absolute()
    {
        var v = H.Drag(H.Engine(e => e.AbsoluteLevels = true), H.Line(0.95, 0, 0.95, 0.95)).Where(x => x.Kind == EventKind.LevelSet).ToArray();
        Ok(v[0].Value == 0 && v[^1].Value == 1);
    }
    public static void SeekSwipeAndTap()
    {
        var e = H.Engine();
        int[] S(params Pt[] p) => H.Of(H.Drag(e, p), EventKind.Seek);
        var r = S(H.Line(0.2, 0.1, 0.7, 0.1));
        Ok(r.Length == 7 && r.All(x => x == 1));
        Ok(S(H.Line(0.7, 0.1, 0.2, 0.1)).All(x => x == -1));
        Ok(S(new(0.8, 0.1), new(0.8, 0.101)) is [1]);
        Ok(S(new(0.2, 0.1), new(0.2, 0.101)) is [-1]);
        Ok(H.Of(H.Drag(e, [new(0.8, 0.1), new(0.8, 0.101)], dt: 0.5), EventKind.Seek).Length == 0);
    }
    public static void Buttons()
    {
        var e = H.Engine();
        int[] P(params Pt[] p) => H.Of(H.Drag(e, p), EventKind.Trigger);
        for (int i = 0; i < 5; i++) { var r = P(new Pt(0.155 + 0.69 * (i + 0.5) / 5, 0.9)); Ok(r.Length == 1 && r[0] == i); }
        Ok(P(H.Line(0.2, 0.9, 0.99, 0.9)) is [4]);
        Ok(P(H.Line(0.5, 0.9, 0.5, 0.4)).Length == 0);
        Ok(P(new Pt(1, 1)).Length == 0);
        e.Layout = e.Layout with { Enabled = new HashSet<Zone> { Zone.Buttons } };
        Ok(P(new Pt(1, 1)) is [4] && P(new Pt(0, 0.9)) is [0]);
    }
    public static void OtherLayouts()
    {
        var e = H.Engine(x => x.Layout = new() { Flipped = true });
        Ok(H.Of(H.Drag(e, [new(0.5, 0.1)]), EventKind.Trigger) is [2] && H.Of(H.Drag(e, H.Line(0.5, 0.1, 0.5, 0.6)), EventKind.Trigger).Length == 0);
        Ok(H.Of(H.Drag(e, [new(0.8, 0.95), new(0.8, 0.951)]), EventKind.Seek) is [1]);
        e = H.Engine();
        Ok(H.Drag(e, [new(1.05, 1.05)])[0].Zone == Zone.Volume);
        e = H.Engine(x => { x.Layout = new() { WideButtons = true }; x.AbsoluteLevels = true; });
        Ok(H.Of(H.Drag(e, [new(0.99, 0.95)]), EventKind.Trigger) is [4] && H.Of(H.Drag(e, [new(0.01, 0.95)]), EventKind.Trigger) is [0]);
        Ok(H.Drag(e, [new(0.95, 0.77)]).Contains(new(EventKind.LevelSet, Zone.Volume, 1)) && H.Drag(e, [new(0.95, 0.01)]).Contains(new(EventKind.LevelSet, Zone.Volume, 0)));
    }
    public static void ReleaseCancels()
    {
        var e = H.Engine();
        H.Drag(e, [new(0.5, 0.9)], lift: false);
        Ok(e.Deactivate() is [{ Kind: EventKind.Ended, Zone: Zone.Buttons }]);
        Ok(e.Process(0, [], 3).Count == 0);
    }
    public static void InactiveIsSilent() => Ok(H.Drag(new(), H.Line(0.95, 0, 0.95, 1)).Count == 0);
    public static void RestingFingerIgnored()
    {
        var e = new PadEngine();
        e.Process(0, [new(3, new(0.5, 0.9))], 1);
        e.Activate(1.01);
        Ok(e.Process(0, [new(3, new(0.6, 0.9))], 1.02).Count == 0);
        Ok(e.Process(0, [], 1.03).Count == 0);
        Ok(H.Of(H.Drag(e, [new(0.5, 0.9)], id: 3), EventKind.Trigger) is [2]);
    }
    public static void StaleTouchNotIgnored()
    {
        var e = new PadEngine();
        e.Process(0, [new(3, new(0.5, 0.9))], 1);
        e.Activate(5);
        Ok(e.Process(0, [new(3, new(0.5, 0.9))], 5.1).Count > 0);
    }
    public static void SecondFingerAndDeviceIgnored()
    {
        var e = H.Engine();
        e.Process(0, [new(1, new(0.95, 0.3), true)], 1);
        Ok(e.Process(9, [new(1, new(0.5, 0.9), true)], 1).Count == 0);
        Ok(e.Process(0, [new(2, new(0.5, 0.9), true)], 1.1) is [{ Kind: EventKind.Ended, Zone: Zone.Volume }]);
        Ok(e.Process(0, [new(2, new(0.55, 0.9))], 1.2).Count == 0);
        Ok(e.Process(0, [], 1.3).Count == 0);
    }
    public static void TapInCenterIsNotShape() => Ok(!H.Drag(H.Engine(), [new(0.5, 0.5), new(0.505, 0.5)]).Any(x => x.Kind == EventKind.Shape));
    /// <summary>Random frames: every Began has exactly one Ended.</summary>
    public static void Fuzz()
    {
        var r = new Random(42);
        var e = new PadEngine();
        int open = 0;
        void Note(List<PadEvent> ev)
        {
            foreach (var x in ev) { if (x.Kind == EventKind.Began) open++; if (x.Kind == EventKind.Ended) open--; Ok(open is 0 or 1); }
        }
        for (int i = 0; i < 100_000; i++)
        {
            double t = i * 0.01;
            if (r.Next(40) == 0) { if (e.IsActive) Note(e.Deactivate()); else e.Activate(t); }
            var touches = Enumerable.Range(0, r.Next(4)).Select(_ => new Touch(r.Next(5), new(r.NextDouble() * 1.2 - 0.1, r.NextDouble() * 1.2 - 0.1), r.Next(2) == 0)).ToArray();
            Note(e.Process(r.Next(2), touches, t));
        }
        Note(e.Deactivate());
        Ok(open == 0);
    }
}

static class ShapeTests
{
    const double Aspect = 1.625;
    static double R(Random r, double a, double b) => a + r.NextDouble() * (b - a);
    static Pt[] Path(PadShape s, Random r)
    {
        Pt[] v = s switch
        {
            PadShape.Triangle => [new(0, 1), new(1, -0.73), new(-1, -0.73), new(0, 1)],
            PadShape.Square => [new(-1, 1), new(1, 1), new(1, -1), new(-1, -1), new(-1, 1)],
            PadShape.Check => [new(-1, 1), new(0, -1), new(1, 1)],
            PadShape.Caret => [new(-1, -1), new(0, 1), new(1, -1)],
            PadShape.Zed => [new(-1, 1), new(1, 1), new(-1, -1), new(1, -1)],
            PadShape.Left => [new(1, 0), new(-1, 0)],
            PadShape.Right => [new(-1, 0), new(1, 0)],
            PadShape.Up => [new(0, -1), new(0, 1)],
            PadShape.Down => [new(0, 1), new(0, -1)],
            _ => Circle(),
        };
        Pt[] Circle() { double a0 = R(r, 0, 6.28), over = R(r, -0.35, 0.35); return Enumerable.Range(0, 61).Select(i => { double a = a0 + i / 60.0 * (2 * Math.PI + over); return new Pt(Math.Cos(a), Math.Sin(a)); }).ToArray(); }
        if (s < PadShape.Left && r.Next(2) == 0) Array.Reverse(v);
        double j = s == PadShape.Circle ? 0 : 0.08;
        v = v.Select(p => new Pt(p.X + R(r, -j, j), p.Y + R(r, -j, j))).ToArray();
        double sx = R(r, 0.15, 0.26), sy = sx * R(r, 0.8, 1.25);
        var q = ShapeRecognizer.Resample(ShapeRecognizer.Rotate(v, R(r, -0.2, 0.2)), 90).Select(p => new Pt(p.X * sx, p.Y * sy)).ToArray();
        // Hand tremor and rounded corners.
        for (int k = 0; k < 4; k++) for (int i = 1; i < q.Length - 1; i++) q[i] = new((q[i - 1].X + q[i].X + q[i + 1].X) / 3, (q[i - 1].Y + q[i].Y + q[i + 1].Y) / 3);
        return q.Select(p => new Pt((p.X + R(r, -0.003, 0.003)) / Aspect + 0.5, p.Y + R(r, -0.003, 0.003) + 0.5)).ToArray();
    }
    public static void Accuracy()
    {
        foreach (var s in Enum.GetValues<PadShape>())
        {
            var r = new Random(7 + (int)s);
            int good = Enumerable.Range(0, 400).Count(_ => ShapeRecognizer.Recognize(Path(s, r), Aspect) == s);
            if (good < 388) Console.WriteLine($"  {s}: {good}/400");
            Ok(good >= 388);
        }
    }
    public static void ScribbleRejected()
    {
        var r = new Random(99);
        Ok(Enumerable.Range(0, 300).Count(_ => ShapeRecognizer.Recognize(Enumerable.Range(0, 12).Select(_ => new Pt(R(r, 0.2, 0.8), R(r, 0.25, 0.75))).ToArray(), Aspect) != null) < 10);
    }
    public static void Degenerate()
    {
        Ok(ShapeRecognizer.Recognize([], 1.6) == null);
        Ok(ShapeRecognizer.Recognize([new(0.5, 0.5), new(0.5, 0.5)], 1.6) == null);
    }
}

static class FrameTests
{
    static RawContact C(int id, double x = 0.5, double y = 0.25, bool tip = true, bool ok = true) => new(id, x, y, tip, ok);
    public static void SingleReport()
    {
        var f = new TouchFrames();
        Ok(f.Add(1, [C(4), C(0, tip: false)]) is [{ Id: 4, IsNew: true, Pos: { X: 0.5, Y: 0.75 } }]);
        Ok(f.Add(1, [C(4)]) is [{ Id: 4, IsNew: false }]);
        Ok(f.Add(1, [C(4, tip: false)]) is []);
        Ok(f.Add(1, [C(4)]) is [{ IsNew: true }]);
    }
    public static void HybridFrameIsSplit()
    {
        var f = new TouchFrames();
        Ok(f.Add(3, [C(1)]) is null);
        Ok(f.Add(0, [C(2)]) is null);
        Ok(f.Add(0, [C(3)]) is [{ Id: 1 }, { Id: 2 }, { Id: 3 }]);
        Ok(f.Add(5, [C(1), C(2)]) is null && f.Add(0, [C(3), C(4)]) is null && f.Add(0, [C(5), C(0)]) is { Count: 5 });
    }
    public static void LostTailDoesNotStick()
    {
        var f = new TouchFrames();
        Ok(f.Add(3, [C(1)]) is null);
        Ok(f.Add(1, [C(7)]) is [{ Id: 7 }]);
    }
    public static void PalmIgnored() => Ok(new TouchFrames().Add(2, [C(1, ok: false), C(2)]) is [{ Id: 2 }]);
}

static class HoldKeyTests
{
    static readonly Key RCtrl = new(0xA3, 0x1D, true), LetterC = new(0x43, 0x2E, false), Esc = new(0x1B, 1, false);
    static HoldKey Opened()
    {
        var h = new HoldKey();
        Ok(h.OnKey(RCtrl, true, 0, false).Swallow);
        Ok(!h.Tick(0.1).Opened && h.Tick(0.15).Opened && h.IsActive);
        return h;
    }
    public static void HoldOpensReleaseCloses()
    {
        var h = Opened();
        var v = h.OnKey(RCtrl, false, 1, false);
        Ok(v.Closed && v.Swallow && v.Send.Count == 0 && !h.IsActive);
    }
    public static void QuickTapGivenBack()
    {
        var h = new HoldKey();
        h.OnKey(RCtrl, true, 0, false);
        var v = h.OnKey(RCtrl, false, 0.05, false);
        Ok(v.Swallow && !v.Closed && v.Send.SequenceEqual([(RCtrl, true), (RCtrl, false)]));
        Ok(!h.Tick(1).Opened);
    }
    /// <summary>Ctrl+C must reach the app in the right order, before and after the panel opens.</summary>
    public static void ShortcutPreserved()
    {
        foreach (bool open in new[] { false, true })
        {
            var h = open ? Opened() : new HoldKey();
            if (!open) h.OnKey(RCtrl, true, 0, false);
            var v = h.OnKey(LetterC, true, 0.5, false);
            Ok(v.Swallow && v.Closed == open && v.Send.SequenceEqual([(RCtrl, true), (LetterC, true)]));
            Ok(!h.OnKey(LetterC, false, 0.6, false).Swallow);
            Ok(!h.OnKey(RCtrl, true, 0.65, false).Swallow && !h.Tick(2).Opened);
            var up = h.OnKey(RCtrl, false, 0.7, false);
            Ok(!up.Swallow && !up.Closed && up.Send.Count == 0);
            Ok(h.OnKey(RCtrl, true, 3, false).Swallow && h.Tick(3.2).Opened);
        }
    }
    public static void EscapeCancels()
    {
        var h = Opened();
        var v = h.OnKey(Esc, true, 1, false);
        Ok(v.Swallow && v.Closed && v.Send.Count == 0);
        Ok(h.OnKey(Esc, false, 1.05, false).Swallow && !h.OnKey(Esc, false, 1.06, false).Swallow);
        Ok(h.OnKey(RCtrl, true, 1.1, false).Swallow && !h.Tick(1.5).Opened && h.OnKey(RCtrl, false, 1.6, false).Swallow);
        Ok(h.OnKey(RCtrl, true, 3, false).Swallow && h.Tick(3.2).Opened);
    }
    public static void OtherModifierHeld()
    {
        var h = new HoldKey();
        Ok(!h.OnKey(RCtrl, true, 0, true).Swallow && !h.Tick(1).Opened && !h.OnKey(RCtrl, false, 1.1, true).Swallow);
    }
    public static void Mouse()
    {
        var h = new HoldKey();
        Ok(!h.OnMouseDown().Swallow);
        h.OnKey(RCtrl, true, 0, false);
        var v = h.OnMouseDown();
        Ok(!v.Swallow && v.Send.SequenceEqual([(RCtrl, true)]) && !h.Tick(1).Opened);
        Ok(Opened().OnMouseDown().Swallow);
        // A separate mouse while the panel is open: an ordinary Ctrl+click.
        var o = Opened(); v = o.OnMouseDown(false);
        Ok(!v.Swallow && v.Closed && v.Send.Count == 1 && v.Send[0].Down && !o.IsActive);
        Ok(!o.OnMouseDown(false).Swallow && o.OnMouseDown(false).Send.Count == 0);
    }
    public static void AltGr()
    {
        Key fake = new(0xA2, HoldKey.AltGrScan, false), ralt = new(0xA5, 0x38, true), q = new(0x51, 0x10, false);
        var h = new HoldKey();
        Ok(!h.OnKey(fake, true, 0, false).Swallow); // the trigger is Ctrl: AltGr is left alone
        h.SetTrigger(0xA5);
        Ok(h.OnKey(fake, true, 0, false).Swallow && h.OnKey(ralt, true, 0, false).Swallow);
        var v = h.OnKey(q, true, 0.05, false); // AltGr+Q = @
        Ok(v.Send.SequenceEqual([(ralt, true), (q, true)]) && !h.OnKey(fake, true, 0.06, false).Swallow);
    }
    /// <summary>If the release is lost (lock screen, UAC), the panel must not stay open and block the mouse.</summary>
    public static void LostReleaseCloses()
    {
        var h = Opened();
        Ok(!h.Tick(30).Closed); // keyboard without repeat: nothing to conclude
        for (int i = 0; i < 20; i++) h.OnKey(RCtrl, true, 30 + i * 0.03, false);
        Ok(!h.Tick(31).Closed && h.Tick(32).Closed && !h.IsActive);
        h = Opened();
        Ok(h.Reset().Closed && !h.IsActive && !h.OnMouseDown().Swallow);
    }
    /// <summary>Random input: opens and closes alternate, and every injected press is eventually released.</summary>
    public static void Fuzz()
    {
        var r = new Random(5);
        var h = new HoldKey();
        bool open = false, held = false, appSees = false;
        void Note(KeyVerdict v, Key? k = null, bool down = false)
        {
            if (v.Opened) { Ok(!open); open = true; }
            if (v.Closed) { Ok(open); open = false; }
            foreach (var (key, d) in v.Send) if (key.Vk == RCtrl.Vk) appSees = d;
            if (!v.Swallow && k is { Vk: 0xA3 }) appSees = down;
            Ok(h.IsActive == open);
        }
        for (int i = 0; i < 200_000; i++)
        {
            double t = i * 0.02;
            switch (r.Next(6))
            {
                case 0: held = !held; Note(h.OnKey(RCtrl, held, t, r.Next(9) == 0), RCtrl, held); if (!held) Ok(!appSees && !open); break;
                case 1: if (held) Note(h.OnKey(RCtrl, true, t, false), RCtrl, true); break;
                case 2: Note(h.OnKey(LetterC, r.Next(2) == 0, t, false)); break;
                case 3: Note(h.OnMouseDown(r.Next(2) == 0)); break;
                case 4: if (r.Next(8) == 0) Note(h.OnKey(Esc, true, t, false)); break;
                default: Note(h.Tick(t)); break;
            }
        }
    }
}
