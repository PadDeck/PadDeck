using System.Runtime.InteropServices;
using PadDraw;
using SkiaSharp;
using static PadDeck.Native;

namespace PadDeck;

public sealed record AppEntry(string Name, string Path);

/// <summary>Real icons of apps, and the list of what is installed (Store apps included).</summary>
static unsafe class AppIcons
{
    [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellItemImageFactory { [PreserveSig] int GetImage(SIZE size, int flags, out nint hbm); }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHCreateItemFromParsingName(string path, nint ctx, in Guid iid, [MarshalAs(UnmanagedType.Interface)] out object? o);
    [StructLayout(LayoutKind.Sequential)] struct BITMAP { public int type, w, h, stride; public ushort planes, bpp; public nint bits; }
    [DllImport("gdi32.dll", EntryPoint = "GetObjectW")] static extern int GetObject(nint h, int n, BITMAP* b);
    [DllImport("gdi32.dll")] static extern int GetDIBits(nint dc, nint bmp, uint start, uint lines, void* bits, BITMAPINFOHEADER* i, uint usage);

    static readonly Dictionary<string, SKImage?> cache = [];

    /// <summary>Null: draw the action's own line icon.</summary>
    public static SKImage? For(PadAction a)
    {
        if (a.Kind != ActionKind.OpenApp || string.IsNullOrEmpty(a.Value) || a.Icon == "notepad") return null;
        if (!cache.TryGetValue(a.Value, out var im)) cache[a.Value] = im = Load(a.Value, 64);
        return im;
    }

    public static SKImage? Load(string path, int size)
    {
        object? o = null;
        try
        {
            if (SHCreateItemFromParsingName(path, 0, typeof(IShellItemImageFactory).GUID, out o) != 0 || o is null) return null;
            if (((IShellItemImageFactory)o).GetImage(new() { W = size, H = size }, 0x4, out nint bmp) != 0) return null; // icon only
            try
            {
                BITMAP b;
                if (GetObject(bmp, sizeof(BITMAP), &b) == 0 || b.w <= 0 || b.h <= 0) return null;
                using var r = new SKBitmap(new SKImageInfo(b.w, b.h, SKColorType.Bgra8888, SKAlphaType.Premul));
                var bi = new BITMAPINFOHEADER { biSize = sizeof(BITMAPINFOHEADER), biWidth = b.w, biHeight = -b.h, biPlanes = 1, biBitCount = 32 };
                nint dc = GetDC(0);
                int n = GetDIBits(dc, bmp, 0, (uint)b.h, (void*)r.GetPixels(), &bi, 0);
                ReleaseDC(0, dc);
                return n == 0 ? null : SKImage.FromBitmap(r);
            }
            finally { DeleteObject(bmp); }
        }
        catch (Exception e) when (e is COMException or InvalidCastException) { return null; }
        finally { if (o != null) Marshal.ReleaseComObject(o); }
    }

    /// <summary>What the Start menu lists.</summary>
    public static List<AppEntry> Installed()
    {
        List<AppEntry> l = [];
        var t = Type.GetTypeFromProgID("Shell.Application");
        if (t is null) return l;
        dynamic shell = Activator.CreateInstance(t)!;
        try
        {
            foreach (dynamic i in shell.NameSpace("shell:AppsFolder").Items())
            {
                string name = i.Name, path = i.Path;
                if (!string.IsNullOrWhiteSpace(name) && !path.StartsWith("http", StringComparison.OrdinalIgnoreCase)) l.Add(new(name, @"shell:AppsFolder\" + path));
            }
        }
        catch (Exception e) when (e is COMException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException) { }
        finally { Marshal.ReleaseComObject(shell); }
        return [.. l.OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase)];
    }
}
