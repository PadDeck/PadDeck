using System.Diagnostics;
using System.Text;
using PadCore;
using static PadDeck.Native;

namespace PadDeck;

/// <summary>Reads fingers from Windows precision touchpads through raw input. Runs entirely on the input thread.</summary>
sealed unsafe class Touchpad
{
    const ushort Digitizer = 0x0D, Generic = 0x01, TouchPadUsage = 0x05, X = 0x30, Y = 0x31, ContactId = 0x51, ContactCount = 0x54, Tip = 0x42, Confidence = 0x47;
    public const uint WM_INPUT = 0x00FF, WM_INPUT_DEVICE_CHANGE = 0x00FE;

    readonly record struct Slot(ushort Link, int MinX, int MaxX, int MinY, int MaxY);
    sealed class Device
    {
        public required byte[] Preparsed; public required Slot[] Slots;
        public double Aspect; public bool HasConfidence; public string Info = "";
        public readonly TouchFrames Frames = new();
    }
    readonly Dictionary<nint, Device?> devices = [];
    byte[] buffer = new byte[1024];

    /// <summary>A complete frame: device, fingers, time in seconds, width/height ratio of the pad.</summary>
    public event Action<long, List<Touch>, double, double>? Frame;
    public int Count { get; private set; }
    public long Reports { get; private set; }

    public void Register(nint hwnd)
    {
        // INPUTSINK: also while another app is in front. DEVNOTIFY: tells about plugging in and out.
        var d = new RAWINPUTDEVICE { usUsagePage = Digitizer, usUsage = TouchPadUsage, dwFlags = 0x100 | 0x2000, hwndTarget = hwnd };
        Must(RegisterRawInputDevices(&d, 1, (uint)sizeof(RAWINPUTDEVICE)), "RegisterRawInputDevices");
        Rescan();
    }

    public void Rescan()
    {
        devices.Clear();
        uint n = 0;
        GetRawInputDeviceList(null, ref n, (uint)sizeof(RAWINPUTDEVICELIST));
        var list = new RAWINPUTDEVICELIST[n + 8];
        n = (uint)list.Length;
        fixed (RAWINPUTDEVICELIST* p = list) n = GetRawInputDeviceList(p, ref n, (uint)sizeof(RAWINPUTDEVICELIST));
        if (n == uint.MaxValue) { Count = 0; return; }
        foreach (var d in list.AsSpan(0, (int)n)) if (d.dwType == 2 && IsTouchpad(d.hDevice)) Get(d.hDevice);
        Count = devices.Values.Count(d => d != null);
    }

    static bool IsTouchpad(nint h)
    {
        var i = new RID_DEVICE_INFO { cbSize = (uint)sizeof(RID_DEVICE_INFO) };
        uint size = i.cbSize;
        return GetRawInputDeviceInfo(h, 0x2000000B, &i, ref size) is > 0 and < uint.MaxValue && i.usagePage == Digitizer && i.usage == TouchPadUsage;
    }

    Device? Get(nint h)
    {
        if (!devices.TryGetValue(h, out var d)) devices[h] = d = Open(h);
        return d;
    }

    static Device? Open(nint h)
    {
        uint size = 0;
        GetRawInputDeviceInfo(h, 0x20000005, null, ref size);
        if (size == 0) return null;
        var pre = new byte[size];
        fixed (byte* p = pre)
        {
            if (GetRawInputDeviceInfo(h, 0x20000005, p, ref size) == uint.MaxValue || HidP_GetCaps(p, out var caps) != HIDP_STATUS_SUCCESS || caps.NumberInputValueCaps == 0) return null;
            var vals = new HIDP_VALUE_CAPS[caps.NumberInputValueCaps];
            ushort n = caps.NumberInputValueCaps;
            fixed (HIDP_VALUE_CAPS* v = vals) if (HidP_GetValueCaps(0, v, ref n, p) != HIDP_STATUS_SUCCESS) return null;
            bool Is(in HIDP_VALUE_CAPS c, ushort page, ushort usage) => c.UsagePage == page && (c.IsRange != 0 ? usage >= c.Usage && usage <= c.UsageMax : usage == c.Usage);

            List<Slot> slots = [];
            double aspect = 0;
            var info = new StringBuilder();
            foreach (var g in vals.Take(n).GroupBy(c => c.LinkCollection))
            {
                if (!g.Any(c => Is(c, Digitizer, ContactId))) continue;
                var x = g.FirstOrDefault(c => Is(c, Generic, X)); var y = g.FirstOrDefault(c => Is(c, Generic, Y));
                if (Range(x) <= 0 || Range(y) <= 0) continue;
                slots.Add(new(g.Key, x.LogicalMin, Max(x), y.LogicalMin, Max(y)));
                double w = x.PhysicalMax - (double)x.PhysicalMin, t = y.PhysicalMax - (double)y.PhysicalMin;
                if (aspect == 0) aspect = w > 0 && t > 0 ? w / t : Range(x) / Range(y);
                info.Append($" [{g.Key}: x {x.LogicalMin}..{Max(x)} ({x.PhysicalMin}..{x.PhysicalMax}) y {y.LogicalMin}..{Max(y)} ({y.PhysicalMin}..{y.PhysicalMax})]");
            }
            if (slots.Count == 0) return null;
            var id = new RID_DEVICE_INFO { cbSize = (uint)sizeof(RID_DEVICE_INFO) };
            uint s = id.cbSize;
            GetRawInputDeviceInfo(h, 0x2000000B, &id, ref s);
            return new Device
            {
                Preparsed = pre, Slots = [.. slots.OrderBy(q => q.Link)], Aspect = Math.Clamp(aspect, 1, 3),
                Info = $"VID {id.vendor:X4} PID {id.product:X4}, report {caps.InputReportByteLength} bytes, aspect {aspect:0.00}, {slots.Count} finger slots:{info}",
            };
        }
        // A 16-bit logical maximum of 65535 arrives as -1.
        static int Max(HIDP_VALUE_CAPS c) => c.LogicalMax < c.LogicalMin && c.BitSize is > 0 and < 32 ? (int)((uint)c.LogicalMax & (1u << c.BitSize) - 1) : c.LogicalMax;
        static double Range(HIDP_VALUE_CAPS c) => (double)Max(c) - c.LogicalMin;
    }

    public void OnInput(nint handle)
    {
        uint header = (uint)sizeof(RAWINPUTHEADER), size = 0;
        GetRawInputData(handle, 0x10000003, null, ref size, header);
        if (size == 0) return;
        if (size > buffer.Length) buffer = new byte[size * 2];
        fixed (byte* p = buffer)
        {
            if (GetRawInputData(handle, 0x10000003, p, ref size, header) == uint.MaxValue) return;
            var h = (RAWINPUTHEADER*)p;
            if (h->dwType != 2 || Get(h->hDevice) is not { } d) return;
            uint len = *(uint*)(p + header), count = *(uint*)(p + header + 4);
            byte* data = p + header + 8;
            if (len == 0 || (ulong)len * count + header + 8 > size) return;
            double now = Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;
            for (uint i = 0; i < count; i++) Report(h->hDevice, d, data + i * len, len, now);
        }
    }

    void Report(nint h, Device d, byte* r, uint len, double now)
    {
        fixed (byte* pre = d.Preparsed)
        {
            // Reports of another kind (configuration, mouse mode) do not carry a finger count.
            if (HidP_GetUsageValue(0, Digitizer, 0, ContactCount, out uint count, pre, r, len) != HIDP_STATUS_SUCCESS) return;
            Reports++;
            List<RawContact> c = [];
            var on = stackalloc ushort[16];
            foreach (var s in d.Slots)
            {
                if (HidP_GetUsageValue(0, Generic, s.Link, X, out uint x, pre, r, len) != HIDP_STATUS_SUCCESS || HidP_GetUsageValue(0, Generic, s.Link, Y, out uint y, pre, r, len) != HIDP_STATUS_SUCCESS
                    || HidP_GetUsageValue(0, Digitizer, s.Link, ContactId, out uint id, pre, r, len) != HIDP_STATUS_SUCCESS) continue;
                uint n = 16;
                bool tip = false, sure = false;
                if (HidP_GetUsages(0, Digitizer, s.Link, on, ref n, pre, r, len) == HIDP_STATUS_SUCCESS)
                    for (int i = 0; i < n; i++) { tip |= on[i] == Tip; sure |= on[i] == Confidence; }
                d.HasConfidence |= sure;
                c.Add(new((int)id, (x - (double)s.MinX) / (s.MaxX - (double)s.MinX), (y - (double)s.MinY) / (s.MaxY - (double)s.MinY), tip, sure || !d.HasConfidence));
            }
            if (d.Frames.Add((int)count, c) is { } f) Frame?.Invoke(h, f, now, d.Aspect);
        }
    }

    public string Describe() => devices.Count == 0 ? "no precision touchpad" : string.Join("\n", devices.Values.Select(d => d?.Info ?? "unsupported device"));
}
