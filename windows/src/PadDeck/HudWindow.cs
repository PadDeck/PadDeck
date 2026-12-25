using System.Runtime.InteropServices;
using PadDraw;
using SkiaSharp;
using static PadDeck.Native;

namespace PadDeck;

/// <summary>The panel on screen: never takes focus, lets clicks through, drawn with per-pixel transparency.</summary>
sealed unsafe class HudWindow : IDisposable
{
    /// <summary>Panel width and the room around it for shadows, in 96-dpi pixels.</summary>
    public const double PanelWidth = 560, Margin = 34;

    readonly WndProc proc;
    readonly nint hwnd;
    nint dc, bitmap, old, bits;
    SKSurface? surface;
    SKImage? glass;
    int w, h;
    RECT at;
    double scale = 1;

    public nint Handle => hwnd;
    public bool Visible { get; private set; }
    public RECT Bounds => at;
    public SKImage? Glass => glass;

    public HudWindow()
    {
        proc = (h, m, a, b) => m switch { 0x84 => -1, 0x21 => 3, _ => DefWindowProc(h, m, a, b) }; // click-through, no activation
        var c = new WNDCLASSEX { cbSize = Marshal.SizeOf<WNDCLASSEX>(), lpfnWndProc = proc, hInstance = GetModuleHandle(null), lpszClassName = "PadDeck.Panel" };
        Must(RegisterClassEx(ref c) != 0, "RegisterClassEx");
        // LAYERED | TRANSPARENT | TOPMOST | TOOLWINDOW | NOACTIVATE
        hwnd = CreateWindowEx(0x80000 | 0x20 | 0x8 | 0x80 | 0x08000000, c.lpszClassName, "PadDeck", 0x80000000, 0, 0, 1, 1, 0, 0, c.hInstance, 0);
        Must(hwnd != 0, "CreateWindowEx");
    }

    /// <summary>Low in the middle of the screen the pointer is on, with a frosted picture of what is behind it.</summary>
    public void Place()
    {
        GetCursorPos(out var p);
        var mon = MonitorFromPoint(p, 2);
        var i = new MONITORINFO { cbSize = sizeof(MONITORINFO) };
        GetMonitorInfo(mon, ref i);
        scale = GetDpiForMonitor(mon, 0, out uint dpi, out _) == 0 ? dpi / 96.0 : 1;
        // Narrow screens get a smaller panel instead of a cut one.
        scale = Math.Min(scale, i.rcWork.Width / (PanelWidth + 2 * Margin));
        int nw = (int)Math.Ceiling((PanelWidth + 2 * Margin) * scale), nh = (int)Math.Ceiling((PanelWidth / 1.625 + 2 * Margin) * scale);
        Resize(nw, nh);
        int x = i.rcWork.Left + (i.rcWork.Width - w) / 2, y = i.rcWork.Bottom - h - (int)(36 * scale);
        at = new() { Left = x, Top = Math.Max(i.rcWork.Top, y) };
        at.Right = at.Left + w; at.Bottom = at.Top + h;
        // While the panel is still fading out, the screen would show the panel itself: keep the earlier picture.
        if (!Visible) Capture();
    }

    SKRect Pad => SKRect.Create((float)(Margin * scale), (float)(Margin * scale), (float)(PanelWidth * scale), (float)(PanelWidth / 1.625 * scale));

    void Capture()
    {
        glass?.Dispose(); glass = null;
        var r = SKRectI.Round(Pad);
        using var b = Grab(at.Left + r.Left, at.Top + r.Top, r.Width, r.Height);
        if (b != null) glass = PadPainter.Frost(b);
    }

    /// <summary>A picture of part of the screen; null when Windows refuses (secure desktop).</summary>
    public static SKBitmap? Grab(int x, int y, int w, int h)
    {
        nint screen = GetDC(0), mem = CreateCompatibleDC(screen);
        var bi = Header(w, h);
        nint bmp = CreateDIBSection(mem, ref bi, 0, out nint px, 0, 0), prev = SelectObject(mem, bmp);
        SKBitmap? r = null;
        if (bmp != 0 && BitBlt(mem, 0, 0, w, h, screen, x, y, 0x00CC0020))
        {
            GdiFlush();
            r = new SKBitmap(new SKImageInfo(w, h, SKColorType.Bgra8888, SKAlphaType.Opaque));
            Buffer.MemoryCopy((void*)px, (void*)r.GetPixels(), r.ByteCount, (long)w * h * 4);
        }
        SelectObject(mem, prev); DeleteObject(bmp); DeleteDC(mem); ReleaseDC(0, screen);
        return r;
    }

    static BITMAPINFOHEADER Header(int w, int h) => new() { biSize = sizeof(BITMAPINFOHEADER), biWidth = w, biHeight = -h, biPlanes = 1, biBitCount = 32 };

    void Resize(int nw, int nh)
    {
        if (nw == w && nh == h && surface != null) return;
        Free();
        w = nw; h = nh;
        var bi = Header(w, h);
        dc = CreateCompatibleDC(0);
        bitmap = CreateDIBSection(dc, ref bi, 0, out bits, 0, 0);
        old = SelectObject(dc, bitmap);
        surface = SKSurface.Create(new SKImageInfo(w, h, SKColorType.Bgra8888, SKAlphaType.Premul), bits, w * 4);
    }

    public void Draw(PadState s, double opacity)
    {
        if (surface is null) return;
        GdiFlush();
        var c = surface.Canvas;
        c.Clear(SKColors.Transparent);
        PadPainter.Draw(c, Pad, s with { Backdrop = glass });
        surface.Flush();
        Present(opacity);
    }

    void Present(double opacity)
    {
        var pos = new POINT { X = at.Left, Y = at.Top }; var size = new SIZE { W = w, H = h }; var zero = new POINT();
        var b = new BLENDFUNCTION { SourceConstantAlpha = (byte)Math.Round(Math.Clamp(opacity, 0, 1) * 255), AlphaFormat = 1 };
        UpdateLayeredWindow(hwnd, 0, &pos, &size, dc, &zero, 0, &b, 2);
        if (!Visible) { Visible = true; SetWindowPos(hwnd, -1, 0, 0, 0, 0, 0x1 | 0x2 | 0x10 | 0x40); } // topmost, shown, not activated
    }
    /// <summary>Changes only the transparency, without drawing again.</summary>
    public void Fade(double opacity) { if (Visible) Present(opacity); }
    public void Hide() { if (Visible) { Visible = false; ShowWindow(hwnd, 0); } }

    void Free()
    {
        surface?.Dispose(); surface = null;
        if (dc != 0) { SelectObject(dc, old); DeleteObject(bitmap); DeleteDC(dc); dc = 0; }
    }
    public void Dispose() { Hide(); Free(); glass?.Dispose(); DestroyWindow(hwnd); }
}
