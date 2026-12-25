using System.Diagnostics;
using System.Runtime.InteropServices;
using PadCore;
using static PadDeck.Native;

namespace PadDeck;

/// <summary>
/// One thread owns the key hook, the mouse hook and the touchpad, so they need no locks and a busy window never slows typing down.
/// If the app dies, Windows removes the hooks by itself.
/// </summary>
sealed unsafe class InputThread
{
    const uint WM_CALL = 0x8001, WM_TIMER = 0x0113;
    readonly HoldKey hold = new();
    readonly PadEngine engine = new();
    readonly Queue<(Key Key, bool Down)> outbox = new();
    readonly Queue<Action> calls = new();
    readonly HashSet<int> swallowed = [];
    readonly WndProc proc;
    readonly HookProc onKey, onMouse;
    Thread? thread;
    nint hwnd, keyHook, mouseHook;
    double aspect, touchedAt = -9;
    bool touching;
    /// <summary>The hook does not say which device moved the pointer. Without a finger on the touchpad it was a mouse; a tap clicks a moment after the finger has left.</summary>
    bool FromTouchpad => touching || Now - touchedAt < 0.5;

    public readonly Touchpad Pad = new();
    /// <summary>All raised on the input thread.</summary>
    public event Action? Opened, Closed;
    public event Action<List<PadEvent>>? Events;
    public event Action<List<Touch>, double>? Fingers;
    public event Action<double>? AspectChanged;
    public bool Running => keyHook != 0;
    public Exception? Failure { get; private set; }

    static double Now => Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;

    public InputThread() { proc = Window; onKey = KeyHook; onMouse = MouseHook; Pad.Frame += OnFrame; }

    public void Start()
    {
        using var ready = new ManualResetEventSlim();
        thread = new Thread(() =>
        {
            try { Setup(); } catch (Exception e) { Failure = e; ready.Set(); return; }
            ready.Set();
            while (GetMessage(out var m, 0, 0, 0) > 0) DispatchMessage(ref m);
        }) { IsBackground = true, Name = "PadDeck input", Priority = ThreadPriority.Highest };
        thread.Start();
        ready.Wait();
    }

    void Setup()
    {
        var inst = GetModuleHandle(null);
        var c = new WNDCLASSEX { cbSize = Marshal.SizeOf<WNDCLASSEX>(), lpfnWndProc = proc, hInstance = inst, lpszClassName = "PadDeck.Input" };
        Must(RegisterClassEx(ref c) != 0, "RegisterClassEx");
        // A normal hidden window rather than a message-only one, so it also hears about sleep and session changes.
        hwnd = CreateWindowEx(0, c.lpszClassName, "PadDeck input", 0, 0, 0, 0, 0, 0, 0, inst, 0);
        Must(hwnd != 0, "CreateWindowEx");
        Pad.Register(hwnd);
    }

    /// <summary>Runs on the input thread.</summary>
    public void Call(Action a) { if (hwnd == 0) return; lock (calls) calls.Enqueue(a); PostMessage(hwnd, WM_CALL, 0, 0); }

    public void Configure(int vk, bool enabled, PadLayout layout, bool absolute, double sensitivity, int buttons) => Call(() =>
    {
        Apply(hold.SetTrigger(vk));
        engine.Layout = layout with { Aspect = aspect > 0 ? aspect : layout.Aspect };
        engine.AbsoluteLevels = absolute; engine.Sensitivity = sensitivity; engine.ButtonCount = buttons;
        if (enabled && keyHook == 0)
        {
            keyHook = SetWindowsHookEx(13, onKey, GetModuleHandle(null), 0);
            if (keyHook == 0) Failure = new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
        }
        else if (!enabled && keyHook != 0) { Apply(hold.Reset()); UnhookWindowsHookEx(keyHook); keyHook = 0; }
    });

    /// <summary>Lock screen, sleep, user switch: let go of everything.</summary>
    public void Release() => Call(() => Apply(hold.Reset()));
    /// <summary>Windows silently drops a hook that was once too slow (sleep, heavy load): putting it in again costs nothing.</summary>
    public void Refresh() => Call(() =>
    {
        if (keyHook == 0 || hold.IsPending || hold.IsActive) return;
        var fresh = SetWindowsHookEx(13, onKey, GetModuleHandle(null), 0);
        if (fresh == 0) return;
        UnhookWindowsHookEx(keyHook);
        keyHook = fresh;
    });
    public void Rescan() => Call(Pad.Rescan);

    public void Stop()
    {
        if (thread is null) return;
        Call(() => { Apply(hold.Reset()); if (keyHook != 0) UnhookWindowsHookEx(keyHook); keyHook = 0; MouseOff(true); DestroyWindow(hwnd); PostQuitMessage(0); });
        thread.Join(1000);
    }

    nint Window(nint h, uint m, nint w, nint l)
    {
        switch (m)
        {
            case Touchpad.WM_INPUT: Pad.OnInput(l); break;
            case Touchpad.WM_INPUT_DEVICE_CHANGE: Pad.Rescan(); return 0;
            case WM_TIMER: Apply(hold.Tick(Now)); return 0;
            case WM_CALL:
                while (true)
                {
                    Action? a;
                    lock (calls) if (!calls.TryDequeue(out a)) break;
                    a();
                }
                if (outbox.Count > 0) { var list = outbox.ToArray(); outbox.Clear(); Keys.Send(list); }
                return 0;
        }
        return DefWindowProc(h, m, w, l);
    }

    void OnFrame(long dev, List<Touch> touches, double time, double ratio)
    {
        if (ratio != aspect) { aspect = ratio; engine.Layout = engine.Layout with { Aspect = ratio }; AspectChanged?.Invoke(ratio); }
        if (touching || touches.Count > 0) touchedAt = Now;
        touching = touches.Count > 0;
        Fingers?.Invoke(touches, time);
        var e = engine.Process(dev, touches, time);
        if (e.Count > 0) Events?.Invoke(e);
    }

    /// <summary>Test entry: a frame as if the touchpad had sent it.</summary>
    public void Inject(List<Touch> touches) => Call(() => OnFrame(-1, touches, Now, 1.625));

    void Apply(KeyVerdict v)
    {
        // Sending from inside a hook would re-enter it: it is done right after the hook returns.
        if (v.Send.Count > 0) { foreach (var x in v.Send) outbox.Enqueue(x); PostMessage(hwnd, WM_CALL, 0, 0); }
        if (v.Opened) { engine.Activate(Now); Opened?.Invoke(); }
        if (v.Closed) { engine.Deactivate(); Closed?.Invoke(); }
        bool busy = hold.IsPending || hold.IsActive;
        if (busy) { MouseOn(); SetTimer(hwnd, 1, 15, 0); }
        else { MouseOff(false); KillTimer(hwnd, 1); }
    }

    static bool Down(int vk) => (GetAsyncKeyState(vk) & 0x8000) != 0;
    bool OthersHeld()
    {
        foreach (int vk in (ReadOnlySpan<int>)[0xA0, 0xA1, 0xA2, 0xA3, 0xA4, 0xA5, 0x5B, 0x5C, 1, 2, 4])
            if (vk != hold.TriggerVk && Down(vk)) return true;
        return false;
    }

    nint KeyHook(int code, nint w, nint l)
    {
        if (code == 0)
        {
            var k = (KBDLLHOOKSTRUCT*)l;
            if (k->dwExtraInfo != Keys.Mark)
            {
                bool down = w is 0x100 or 0x104;
                bool others = down && k->vkCode == hold.TriggerVk && !hold.IsPending && !hold.IsActive && OthersHeld();
                var v = hold.OnKey(new(k->vkCode, k->scanCode, (k->flags & 1) != 0), down, Now, others);
                Apply(v);
                if (v.Swallow) return 1;
            }
        }
        return CallNextHookEx(0, code, w, l);
    }

    // The mouse hook exists only while the key is held, so ordinary pointer movement costs nothing.
    void MouseOn() { if (mouseHook == 0) mouseHook = SetWindowsHookEx(14, onMouse, GetModuleHandle(null), 0); }
    void MouseOff(bool force) { if (mouseHook != 0 && (force || swallowed.Count == 0)) { UnhookWindowsHookEx(mouseHook); mouseHook = 0; swallowed.Clear(); } }

    nint MouseHook(int code, nint w, nint l)
    {
        if (code == 0 && ((MSLLHOOKSTRUCT*)l)->dwExtraInfo != Keys.Mark)
        {
            int msg = (int)w, x = msg is 0x20B or 0x20C ? 4 + (((MSLLHOOKSTRUCT*)l)->mouseData >> 16) : 0;
            switch (msg)
            {
                case 0x200 or 0x20A or 0x20E: // move, wheel, horizontal wheel
                    if (!hold.IsActive) break;
                    if (FromTouchpad) return 1;
                    // Ctrl+wheel with a mouse zooms: this first notch only gives the key back.
                    if (msg != 0x200) { Apply(hold.OnMouseDown(false)); return 1; }
                    break;
                case 0x201 or 0x204 or 0x207 or 0x20B:
                    var v = hold.OnMouseDown(FromTouchpad);
                    Apply(v);
                    if (v.Swallow) { swallowed.Add(msg + 1 + x * 0x1000); return 1; }
                    if (v.Send.Count > 0)
                    {
                        // Ctrl must arrive before the click: hold the click back and send it after the key.
                        Replay(msg, x);
                        return 1;
                    }
                    break;
                case 0x202 or 0x205 or 0x208 or 0x20C:
                    // The release of a swallowed click is swallowed too, never anything else.
                    if (swallowed.Remove(msg + x * 0x1000)) { if (!hold.IsActive && !hold.IsPending) Call(() => MouseOff(false)); return 1; }
                    break;
            }
        }
        return CallNextHookEx(0, code, w, l);
    }

    void Replay(int msg, int x)
    {
        uint flag = msg switch { 0x201 => 2, 0x204 => 8, 0x207 => 0x20, _ => 0x80 };
        // Left and right are swapped for left-handed users: SendInput speaks of physical buttons.
        if (GetSystemMetrics(23) != 0 && flag is 2 or 8) flag = flag == 2 ? 8u : 2u;
        var keys = outbox.ToArray();
        outbox.Clear();
        Call(() =>
        {
            Keys.Send(keys);
            var i = new INPUT { type = 0 };
            i.u.mi = new() { dwFlags = flag, mouseData = (uint)(x > 4 ? x - 4 : 0), dwExtraInfo = Keys.Mark };
            SendInput(1, &i, sizeof(INPUT));
        });
    }
    [DllImport("user32.dll")] static extern int GetSystemMetrics(int i);
}
