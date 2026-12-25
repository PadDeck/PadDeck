using System.Runtime.InteropServices;
using PadCore;
using static PadDeck.Native;

namespace PadDeck;

/// <summary>Sends keystrokes. Our own events carry a mark so the hook lets them through.</summary>
static unsafe class Keys
{
    public static readonly nint Mark = 0x50414444;
    public const int Win = 0x5B, Shift = 0xA0, Left = 0x25, Right = 0x27, PrtSc = 0x2C, NextTrack = 0xB0, PrevTrack = 0xB1, PlayPause = 0xB3, VolumeMute = 0xAD;

    static bool IsExtended(int vk) => vk is 0x21 or 0x22 or 0x23 or 0x24 or 0x25 or 0x26 or 0x27 or 0x28 or 0x2C or 0x2D or 0x2E or 0x5B or 0x5C or 0xA3 or 0xA5 or >= 0xA6 and <= 0xB7;

    public static bool Send(IReadOnlyList<(Key Key, bool Down)> list)
    {
        if (list.Count == 0) return true;
        var a = stackalloc INPUT[list.Count];
        for (int i = 0; i < list.Count; i++)
        {
            var (k, down) = list[i];
            a[i] = new() { type = 1 };
            a[i].u.ki = new() { wVk = (ushort)k.Vk, wScan = (ushort)(k.Scan & 0xFF), dwFlags = (k.Extended ? 1u : 0) | (down ? 0u : 2), dwExtraInfo = Mark };
        }
        return SendInput((uint)list.Count, a, sizeof(INPUT)) == list.Count;
    }
    /// <summary>Presses a combination: the modifiers first, released in reverse.</summary>
    public static bool Press(params int[] vks)
    {
        var l = vks.Select(v => (new Key(v, 0, IsExtended(v)), true)).ToList();
        l.AddRange(vks.Reverse().Select(v => (new Key(v, 0, IsExtended(v)), false)));
        return Send(l);
    }
}
