namespace PadCore;

/// <summary>One finger from a precision touchpad report. X and Y are 0..1 with y growing downwards, as the hardware sends them.</summary>
public readonly record struct RawContact(int Id, double X, double Y, bool Tip, bool Confident = true);

/// <summary>
/// Builds whole frames out of HID reports. In "hybrid" mode a frame with many fingers is split across several
/// reports: the first carries the total count, the following ones say 0.
/// </summary>
public sealed class TouchFrames
{
    readonly List<RawContact> pending = [];
    HashSet<int> previous = [];
    int expected;

    /// <summary>Returns a complete frame, or null while more reports are expected.</summary>
    public List<Touch>? Add(int contactCount, IReadOnlyList<RawContact> contacts)
    {
        if (contactCount > 0) { pending.Clear(); expected = contactCount; }
        else if (expected == 0) { pending.Clear(); return Finish(); }
        foreach (var c in contacts) { if (pending.Count >= expected) break; pending.Add(c); }
        return pending.Count >= expected ? Finish() : null;
    }

    List<Touch> Finish()
    {
        expected = 0;
        List<Touch> o = [];
        // A palm (not confident) or a lifted finger is not a touch.
        foreach (var c in pending) if (c.Tip && c.Confident) o.Add(new(c.Id, new(c.X, 1 - c.Y), !previous.Contains(c.Id)));
        previous = o.Select(t => t.Id).ToHashSet();
        pending.Clear();
        return o;
    }
}
