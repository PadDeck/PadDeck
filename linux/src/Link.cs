using System.Globalization;
using System.Net.Sockets;
using System.Text;
using PadCore;
using PadDraw;

namespace PadDeck;

/// <summary>The connection to the input service (helper/paddeckd.c). It alone reads the devices; here arrive only "the key is held" and finger positions.</summary>
sealed class Link
{
    public static string Path = Environment.GetEnvironmentVariable("PADDECK_SOCKET") ?? "/run/paddeck/input.sock";

    readonly PadEngine engine = new();
    readonly Lock gate = new();
    readonly Dictionary<int, TouchFrames> frames = [];
    readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
    Socket? socket;
    string key = "off";
    bool watch;
    double aspect;
    volatile bool stopped;

    /// <summary>All raised on the reading thread.</summary>
    public event Action? Opened, Closed, StatusChanged;
    public event Action<List<PadEvent>>? Events;
    public event Action<List<Touch>>? Fingers;
    public bool Connected { get; private set; }
    public int Pads { get; private set; }
    public int Keyboards { get; private set; }
    /// <summary>How many keyboards the service holds: 0 means the key cannot work, -1 that it could not make its own keyboard.</summary>
    public int Taken { get; private set; }

    public static int Code(TriggerKey k) => k switch { TriggerKey.RightCtrl => 97, TriggerKey.RightAlt => 100, TriggerKey.RightShift => 54, TriggerKey.LeftCtrl => 29, _ => 58 };

    public void Start() => new Thread(Run) { IsBackground = true, Name = "PadDeck input", Priority = ThreadPriority.AboveNormal }.Start();
    public void Stop() { stopped = true; Drop(); }
    void Drop() { lock (gate) { try { socket?.Shutdown(SocketShutdown.Both); } catch (SocketException) { } catch (ObjectDisposedException) { } } }

    public void Configure(TriggerKey trigger, bool enabled, PadLayout layout, bool absolute, double sensitivity, int buttons)
    {
        lock (gate)
        {
            engine.Layout = layout with { Aspect = aspect > 0 ? aspect : layout.Aspect };
            engine.AbsoluteLevels = absolute; engine.Sensitivity = sensitivity; engine.ButtonCount = buttons;
            var next = enabled ? $"on {Code(trigger)}" : "off";
            if (next == key) return;
            key = next;
            Send(key); // under the same lock, so that an older choice cannot arrive after a newer one
        }
    }
    /// <summary>Finger positions also while the panel is closed: for the picture in the settings.</summary>
    public void Watch(bool on) { watch = on; Send(on ? "watch 1" : "watch 0"); }
    public bool Send(string line)
    {
        lock (gate)
        {
            if (socket is not { Connected: true } s) return false;
            try { s.Send(Encoding.ASCII.GetBytes(line + "\n")); return true; } catch (Exception e) when (e is SocketException or ObjectDisposedException) { return false; }
        }
    }

    void Run()
    {
        while (!stopped)
        {
            try
            {
                using var s = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
                s.Connect(new UnixDomainSocketEndPoint(Path));
                lock (gate) { socket = s; frames.Clear(); }
                using var r = new StreamReader(new NetworkStream(s), Encoding.ASCII);
                // The service says hello only to the app it accepts; anybody else is hung up on.
                while (r.ReadLine() is { } line)
                {
                    if (!Connected) { Connected = true; lock (gate) Send(key); if (watch) Send("watch 1"); StatusChanged?.Invoke(); }
                    Take(line.Split(' '));
                }
            }
            catch (Exception e) when (e is SocketException or IOException or ObjectDisposedException) { }
            lock (gate) { socket = null; if (engine.IsActive) engine.Deactivate(); }
            if (Connected) { Connected = false; Pads = Keyboards = Taken = 0; Closed?.Invoke(); StatusChanged?.Invoke(); }
            for (int i = 0; i < 10 && !stopped; i++) Thread.Sleep(150);
        }
    }

    double Now => clock.Elapsed.TotalSeconds;
    static double Number(string s) => double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : 0;

    void Take(string[] w)
    {
        switch (w[0])
        {
            case "pad" when w.Length == 3:
                Pads = (int)Number(w[1]);
                if (Number(w[2]) / 1000 is > 0 and var a) lock (gate) { aspect = a; engine.Layout = engine.Layout with { Aspect = a }; }
                StatusChanged?.Invoke();
                break;
            case "kbd" when w.Length == 3: (Keyboards, Taken) = ((int)Number(w[1]), (int)Number(w[2])); StatusChanged?.Invoke(); break;
            case "open": lock (gate) engine.Activate(Now); Opened?.Invoke(); break;
            case "close": lock (gate) engine.Deactivate(); Closed?.Invoke(); break;
            case "t" when w.Length % 3 == 2:
                int dev = (int)Number(w[1]);
                var c = new List<RawContact>();
                for (int i = 2; i + 2 < w.Length; i += 3) c.Add(new((int)Number(w[i]), Number(w[i + 1]), Number(w[i + 2]), true));
                if (!frames.TryGetValue(dev, out var f)) frames[dev] = f = new();
                if (f.Add(c.Count, c) is not { } touches) return;
                Fingers?.Invoke(touches);
                List<PadEvent> e;
                lock (gate) e = engine.Process(dev, touches, Now);
                if (e.Count > 0) Events?.Invoke(e);
                break;
        }
    }
}
