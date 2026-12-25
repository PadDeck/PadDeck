using System.Runtime.InteropServices;
using PadDraw;
using SkiaSharp;

namespace PadDeck;

/// <summary>
/// The panel on screen. A plain X11 window that the window manager does not manage: it never takes focus, lets clicks
/// through and stays on top. Under Wayland the same window goes through XWayland, which every Ubuntu desktop has.
/// </summary>
sealed unsafe class Panel : IDisposable
{
    const string X = "libX11.so.6";
    [DllImport(X)] static extern nint XOpenDisplay(string? name);
    [DllImport(X)] static extern int XCloseDisplay(nint d);
    [DllImport(X)] static extern int XDefaultScreen(nint d);
    [DllImport(X)] static extern nint XRootWindow(nint d, int screen);
    [DllImport(X)] static extern int XDisplayWidth(nint d, int screen);
    [DllImport(X)] static extern int XDisplayHeight(nint d, int screen);
    [DllImport(X)] static extern int XMatchVisualInfo(nint d, int screen, int depth, int cls, out VisualInfo v);
    [DllImport(X)] static extern nint XCreateColormap(nint d, nint w, nint visual, int alloc);
    [DllImport(X)] static extern nint XCreateWindow(nint d, nint parent, int x, int y, uint w, uint h, uint border, int depth, uint cls, nint visual, nint mask, ref Attributes a);
    [DllImport(X)] static extern int XStoreName(nint d, nint w, string s);
    [DllImport(X)] static extern int XMoveResizeWindow(nint d, nint w, int x, int y, uint wd, uint h);
    [DllImport(X)] static extern int XMapRaised(nint d, nint w);
    [DllImport(X)] static extern int XUnmapWindow(nint d, nint w);
    [DllImport(X)] static extern int XDestroyWindow(nint d, nint w);
    [DllImport(X)] static extern nint XCreateGC(nint d, nint w, nint mask, nint values);
    [DllImport(X)] static extern int XSync(nint d, int discard);
    [DllImport(X)] static extern nint XCreateImage(nint d, nint visual, uint depth, int format, int offset, nint data, uint w, uint h, int pad, int stride);
    [DllImport(X)] static extern int XPutImage(nint d, nint w, nint gc, nint image, int sx, int sy, int dx, int dy, uint wd, uint h);
    [DllImport(X)] static extern Image* XGetImage(nint d, nint w, int x, int y, uint wd, uint h, nuint planes, int format);
    [DllImport(X)] static extern int XFree(nint p);
    [DllImport(X)] static extern int XQueryPointer(nint d, nint w, out nint root, out nint child, out int rx, out int ry, out int wx, out int wy, out uint mask);
    [DllImport(X)] static extern int XGetWindowProperty(nint d, nint w, nint name, nint offset, nint length, int delete, nint type, out nint actual, out int format, out nuint items, out nuint left, out nint data);
    [DllImport("libXext.so.6")] static extern void XShapeCombineRectangles(nint d, nint w, int kind, int x, int y, nint rects, int n, int op, int order);
    [DllImport("libXrandr.so.2")] static extern Monitor* XRRGetMonitors(nint d, nint w, int active, out int n);
    [DllImport("libXrandr.so.2")] static extern void XRRFreeMonitors(Monitor* m);

    [StructLayout(LayoutKind.Sequential)] struct VisualInfo { public nint visual, id; public int screen, depth, cls; public nint r, g, b; public int size, bits; }
    [StructLayout(LayoutKind.Sequential)]
    struct Attributes { public nint backPixmap, backPixel, borderPixmap, borderPixel; public int bitGravity, winGravity, backing; public nint planes, pixel; public int saveUnder; public nint events, propagate; public int overrideRedirect; public nint colormap, cursor; }
    [StructLayout(LayoutKind.Sequential)] struct Image { public int width, height, xoffset, format; public nint data; public int byteOrder, unit, bitOrder, pad, depth, stride, bpp; }
    [StructLayout(LayoutKind.Sequential)] struct Monitor { public nint name; public int primary, automatic, outputs, x, y, w, h, mw, mh; public nint list; }

    public const double PanelWidth = 560, Margin = 34;
    static readonly bool Wayland = Environment.GetEnvironmentVariable("XDG_SESSION_TYPE") == "wayland" || !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WAYLAND_DISPLAY"));

    readonly nint display, root, window, gc;
    readonly int screen;
    readonly VisualInfo visual;
    SKSurface? surface, shown;
    nint bits;
    SKImage? glass;
    int x, y, w, h;
    double scale = 1;

    public bool Visible { get; private set; }
    public bool Works => window != 0;

    public Panel()
    {
        display = XOpenDisplay(null);
        if (display == 0) return;
        screen = XDefaultScreen(display);
        root = XRootWindow(display, screen);
        if (XMatchVisualInfo(display, screen, 32, 4, out visual) == 0) return;
        var a = new Attributes { overrideRedirect = 1, colormap = XCreateColormap(display, root, visual.visual, 0) };
        window = XCreateWindow(display, root, 0, 0, 1, 1, 0, 32, 1, visual.visual, 1 << 1 | 1 << 3 | 1 << 9 | 1 << 13, ref a);
        XStoreName(display, window, "PadDeck panel");
        XShapeCombineRectangles(display, window, 2, 0, 0, 0, 0, 0, 0); // an empty input area: clicks go to what is behind
        gc = XCreateGC(display, window, 0, 0);
        XSync(display, 0);
    }

    (int X, int Y, int W, int H) Screen()
    {
        (int, int, int, int) r = (0, 0, XDisplayWidth(display, screen), XDisplayHeight(display, screen));
        var m = XRRGetMonitors(display, root, 1, out int n);
        if (m == null) return r;
        XQueryPointer(display, root, out _, out _, out int px, out int py, out _, out _, out _);
        if (n > 0) r = (m[0].x, m[0].y, m[0].w, m[0].h); // no main screen set: the first one, not all of them together
        for (int i = 0; i < n; i++)
            // Wayland does not say where the pointer is, so there the main screen is used.
            if (n == 1 || (Wayland ? m[i].primary != 0 : px >= m[i].x && px < m[i].x + m[i].w && py >= m[i].y && py < m[i].y + m[i].h)) { r = (m[i].x, m[i].y, m[i].w, m[i].h); break; }
        XRRFreeMonitors(m);
        return r;
    }

    /// <summary>Read from the root window every time: Xlib itself remembers the value from when the program started.</summary>
    double Dpi()
    {
        if (XGetWindowProperty(display, root, 23, 0, 1 << 20, 0, 31, out _, out int format, out nuint n, out _, out nint data) != 0 || data == 0) return 96; // RESOURCE_MANAGER, STRING
        var t = format == 8 ? Marshal.PtrToStringAnsi(data, (int)n) : "";
        XFree(data);
        var line = t.Split('\n').FirstOrDefault(l => l.StartsWith("Xft.dpi:"));
        return line != null && double.TryParse(line[8..].Trim(), System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : 96;
    }

    /// <summary>Low in the middle of the screen, with a frosted picture of what is behind it where the desktop allows one.</summary>
    public void Place()
    {
        if (!Works) return;
        var s = Screen();
        scale = Math.Clamp(Dpi() / 96, 1, 4);
        scale = Math.Min(scale, s.W / (PanelWidth + 2 * Margin));
        int nw = (int)Math.Ceiling((PanelWidth + 2 * Margin) * scale), nh = (int)Math.Ceiling((PanelWidth / 1.625 + 2 * Margin) * scale);
        if (nw != w || nh != h || surface is null)
        {
            Free();
            (w, h) = (nw, nh);
            bits = Marshal.AllocHGlobal(w * h * 4);
            var i = new SKImageInfo(w, h, SKColorType.Bgra8888, SKAlphaType.Premul);
            surface = SKSurface.Create(i);
            shown = SKSurface.Create(i, bits, w * 4);
        }
        x = s.X + (s.W - w) / 2;
        y = Math.Max(s.Y, s.Y + s.H - h - (int)(36 * scale));
        XMoveResizeWindow(display, window, x, y, (uint)w, (uint)h);
        if (!Visible) Capture(s);
    }

    SKRect Pad => SKRect.Create((float)(Margin * scale), (float)(Margin * scale), (float)(PanelWidth * scale), (float)(PanelWidth / 1.625 * scale));

    void Capture((int X, int Y, int W, int H) s)
    {
        glass?.Dispose(); glass = null;
        if (Wayland) return; // other windows cannot be seen from here: the designs then draw their own glass
        var r = SKRectI.Round(Pad); r.Offset(x, y);
        r.Intersect(new SKRectI(s.X, s.Y, s.X + s.W, s.Y + s.H));
        if (r.Width < 16 || r.Height < 16) return;
        var im = XGetImage(display, root, r.Left, r.Top, (uint)r.Width, (uint)r.Height, nuint.MaxValue, 2);
        if (im == null) return;
        if (im->bpp == 32)
        {
            using var b = new SKBitmap();
            b.InstallPixels(new SKImageInfo(r.Width, r.Height, SKColorType.Bgra8888, SKAlphaType.Opaque), im->data, im->stride);
            glass = PadPainter.Frost(b);
        }
        XFree(im->data); XFree((nint)im);
    }

    public void Draw(PadState s, double opacity)
    {
        if (surface is null) return;
        surface.Canvas.Clear(SKColors.Transparent);
        PadPainter.Draw(surface.Canvas, Pad, s with { Backdrop = glass });
        Present(opacity);
    }
    void Present(double opacity)
    {
        using (var p = new SKPaint { Color = SKColors.White.WithAlpha((byte)Math.Round(Math.Clamp(opacity, 0, 1) * 255)), BlendMode = SKBlendMode.Src }) { shown!.Canvas.DrawSurface(surface, 0, 0, p); shown.Flush(); }
        if (!Visible) { Visible = true; XMapRaised(display, window); }
        var im = XCreateImage(display, visual.visual, 32, 2, 0, bits, (uint)w, (uint)h, 32, w * 4);
        XPutImage(display, window, gc, im, 0, 0, 0, 0, (uint)w, (uint)h);
        XFree(im);
        XSync(display, 1);
    }
    /// <summary>Changes only the transparency, without drawing again.</summary>
    public void Fade(double opacity) { if (Visible) Present(opacity); }
    public void Hide() { if (!Visible) return; Visible = false; XUnmapWindow(display, window); XSync(display, 1); }

    void Free() { surface?.Dispose(); shown?.Dispose(); surface = shown = null; if (bits != 0) Marshal.FreeHGlobal(bits); bits = 0; }
    public void Dispose() { if (display == 0) return; Hide(); Free(); glass?.Dispose(); if (window != 0) XDestroyWindow(display, window); XCloseDisplay(display); }
}
