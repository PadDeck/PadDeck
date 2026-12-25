namespace PadCore;

/// <summary>A key event as the low-level hook reports it.</summary>
public readonly record struct Key(int Vk, int Scan, bool Extended);

public sealed class KeyVerdict
{
    public bool Swallow, Opened, Closed;
    /// <summary>Events to send in place of the swallowed ones, in order.</summary>
    public readonly List<(Key Key, bool Down)> Send = [];
}

/// <summary>
/// Decides what holding the trigger key means. The key is withheld from apps while the panel may open,
/// otherwise the arrow keys we send would arrive as Ctrl+Arrow. An ordinary shortcut (Ctrl+C) or a quick tap
/// is given back unchanged.
/// </summary>
public sealed class HoldKey
{
    public const double Delay = 0.14;
    /// <summary>The fake left Ctrl Windows adds before AltGr.</summary>
    public const int AltGrScan = 0x21D;
    public const int VkRightAlt = 0xA5, VkLeftCtrl = 0xA2, VkEscape = 0x1B;
    /// <summary>A held key repeats; once repeats were seen, this long a silence means its release was lost.</summary>
    public const double SilenceLimit = 1.2;

    enum State { Idle, Pending, Active, Cancelled, Passing }
    State state;
    Key trigger;
    double pressedAt, lastSeen;
    int repeats;
    bool escape;

    public int TriggerVk { get; private set; } = 0xA3;
    public bool IsActive => state == State.Active;
    public bool IsPending => state == State.Pending;

    public KeyVerdict SetTrigger(int vk)
    {
        if (vk == TriggerVk) return new();
        var v = Reset();
        TriggerVk = vk;
        return v;
    }

    /// <summary>Safe return from any state. The user may still be holding the key, so its release passes through.</summary>
    public KeyVerdict Reset()
    {
        var v = new KeyVerdict { Closed = state == State.Active };
        state = State.Idle;
        return v;
    }

    /// <param name="othersHeld">Another modifier or mouse button is already down.</param>
    public KeyVerdict OnKey(Key k, bool down, double time, bool othersHeld)
    {
        var v = new KeyVerdict();
        if (TriggerVk == VkRightAlt && k.Vk == VkLeftCtrl && k.Scan == AltGrScan) { v.Swallow = state != State.Passing; return v; }

        if (k.Vk == TriggerVk)
        {
            if (down)
            {
                switch (state)
                {
                    case State.Idle:
                        if (othersHeld) { state = State.Passing; break; }
                        state = State.Pending; trigger = k; pressedAt = lastSeen = time; repeats = 0;
                        v.Swallow = true;
                        break;
                    case State.Passing: break;
                    default: lastSeen = time; repeats++; v.Swallow = true; break;
                }
                return v;
            }
            switch (state)
            {
                case State.Pending: v.Swallow = true; v.Send.Add((trigger, true)); v.Send.Add((trigger, false)); break;
                case State.Active: v.Swallow = v.Closed = true; break;
                case State.Cancelled: v.Swallow = true; break;
            }
            state = State.Idle;
            return v;
        }

        // Apps must not see the release of an Esc they never saw pressed.
        if (!down && k.Vk == VkEscape && escape) { escape = false; v.Swallow = true; return v; }
        if (!down || state is State.Idle or State.Passing) return v;
        if (state == State.Active && k.Vk == VkEscape) { v.Swallow = v.Closed = escape = true; state = State.Cancelled; return v; }
        // An ordinary shortcut: hand the key back first, then the other key, so apps see the right order.
        v.Swallow = true;
        v.Closed = state == State.Active;
        v.Send.Add((trigger, true));
        v.Send.Add((k, true));
        state = State.Passing;
        return v;
    }

    /// <summary>
    /// Ctrl+click before the panel opened stays Ctrl+click. While it is open, clicks of the touchpad are swallowed,
    /// but a click or a wheel turn of a separate mouse means an ordinary Ctrl+click: the panel makes way.
    /// </summary>
    public KeyVerdict OnMouseDown(bool fromTouchpad = true)
    {
        var v = new KeyVerdict { Swallow = state == State.Active && fromTouchpad, Closed = state == State.Active && !fromTouchpad };
        if (state == State.Pending || v.Closed) { v.Send.Add((trigger, true)); state = State.Passing; }
        return v;
    }

    /// <summary>Called periodically: opens the panel after the delay and closes it when the key's release got lost.</summary>
    public KeyVerdict Tick(double time)
    {
        var v = new KeyVerdict();
        if (state == State.Pending && time - pressedAt >= Delay) { state = State.Active; v.Opened = true; }
        else if (state is State.Active or State.Cancelled && repeats >= 3 && time - lastSeen > SilenceLimit) { v.Closed = state == State.Active; state = State.Idle; }
        return v;
    }
}
