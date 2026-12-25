using SkiaSharp;

namespace PadDraw;

/// <summary>Own line icons on a 24x24 grid, so nothing depends on fonts being installed. "F" parts are filled, the rest stroked.</summary>
public static class Icons
{
    static readonly Dictionary<string, (string Stroke, string Fill)> Src = new()
    {
        ["sun"] = ("M12 2.5V4.5M12 19.5V21.5M2.5 12H4.5M19.5 12H21.5M5.3 5.3L6.7 6.7M17.3 17.3L18.7 18.7M18.7 5.3L17.3 6.7M6.7 17.3L5.3 18.7", "M12 7.6A4.4 4.4 0 1 0 12 16.4A4.4 4.4 0 1 0 12 7.6Z"),
        ["vol0"] = ("M16 9.5L21 14.5M21 9.5L16 14.5", "M3 9.2H6.6L11.5 5V19L6.6 14.8H3Z"),
        ["vol1"] = ("M15 9.6A3.4 3.4 0 0 1 15 14.4", "M3 9.2H6.6L11.5 5V19L6.6 14.8H3Z"),
        ["vol2"] = ("M15 9.6A3.4 3.4 0 0 1 15 14.4M17.4 7.2A6.8 6.8 0 0 1 17.4 16.8", "M3 9.2H6.6L11.5 5V19L6.6 14.8H3Z"),
        ["vol3"] = ("M15 9.6A3.4 3.4 0 0 1 15 14.4M17.4 7.2A6.8 6.8 0 0 1 17.4 16.8M19.8 4.8A10.2 10.2 0 0 1 19.8 19.2", "M3 9.2H6.6L11.5 5V19L6.6 14.8H3Z"),
        ["playpause"] = ("", "M3.5 6V18L12 12ZM14 6.2H16.4V17.8H14ZM18.6 6.2H21V17.8H18.6Z"),
        ["next"] = ("M19 6V18", "M5 6V18L16 12Z"),
        ["prev"] = ("M5 6V18", "M19 6V18L8 12Z"),
        ["forward"] = ("", "M3 6V18L12 12ZM12 6V18L21 12Z"),
        ["back"] = ("", "M21 6V18L12 12ZM12 6V18L3 12Z"),
        ["screenshot"] = ("M4 8V5.5A1.5 1.5 0 0 1 5.5 4H8M16 4H18.5A1.5 1.5 0 0 1 20 5.5V8M20 16V18.5A1.5 1.5 0 0 1 18.5 20H16M8 20H5.5A1.5 1.5 0 0 1 4 18.5V16M12 8.7A3.3 3.3 0 1 0 12 15.3A3.3 3.3 0 1 0 12 8.7Z", ""),
        ["snip"] = ("M7 3V17H21M3 7H17V21", ""),
        ["desktop"] = ("M4.5 4H19.5A1.5 1.5 0 0 1 21 5.5V15.5A1.5 1.5 0 0 1 19.5 17H4.5A1.5 1.5 0 0 1 3 15.5V5.5A1.5 1.5 0 0 1 4.5 4ZM9 20.5H15M12 17V20.5", ""),
        ["taskview"] = ("M5 5H12.5V12H5ZM15.5 5H19V12H15.5ZM5 15H9V19H5ZM12 15H19V19H12Z", ""),
        ["app"] = ("M5.5 4H18.5A1.5 1.5 0 0 1 20 5.5V18.5A1.5 1.5 0 0 1 18.5 20H5.5A1.5 1.5 0 0 1 4 18.5V5.5A1.5 1.5 0 0 1 5.5 4ZM4 8.6H20", ""),
        ["notepad"] = ("M6.5 4.5H17.5A1.2 1.2 0 0 1 18.7 5.7V19.3A1.2 1.2 0 0 1 17.5 20.5H6.5A1.2 1.2 0 0 1 5.3 19.3V5.7A1.2 1.2 0 0 1 6.5 4.5ZM8.5 2.8V6M12 2.8V6M15.5 2.8V6M8.5 10H15.5M8.5 13.3H15.5M8.5 16.6H12.5", ""),
        ["globe"] = ("M12 3A9 9 0 1 0 12 21A9 9 0 1 0 12 3ZM3 12H21M12 3C7.3 8 7.3 16 12 21C16.7 16 16.7 8 12 3Z", ""),
        ["search"] = ("M10.5 4A6.5 6.5 0 1 0 10.5 17A6.5 6.5 0 1 0 10.5 4ZM15.3 15.3L20.5 20.5", ""),
        ["lock"] = ("M8 10.5V7.5A4 4 0 0 1 16 7.5V10.5", "M6.5 10.5H17.5A1.2 1.2 0 0 1 18.7 11.7V19.3A1.2 1.2 0 0 1 17.5 20.5H6.5A1.2 1.2 0 0 1 5.3 19.3V11.7A1.2 1.2 0 0 1 6.5 10.5Z"),
        ["moon"] = ("", "M20 14.2A8.4 8.4 0 1 1 9.8 4A6.8 6.8 0 0 0 20 14.2Z"),
        ["none"] = ("M12 4.5A7.5 7.5 0 1 0 12 19.5A7.5 7.5 0 1 0 12 4.5ZM6.8 6.8L17.2 17.2", ""),
        ["scribble"] = ("M3.5 17C6 9 9.5 4 11.3 5.6C13.4 7.6 6.4 16.6 8.7 18C11 19.2 14 9 16.2 10.2C18 11.3 13.5 17.3 15.6 18.2C17.2 18.8 19 16.6 20.5 14.6", ""),
        ["warn"] = ("M12 9.5V14M12 16.9V17M12 3.8L21.3 19.8H2.7Z", ""),
        ["question"] = ("M9 9.2A3 3 0 1 1 12.6 12.1C12 12.4 12 13 12 13.9M12 16.8V16.9M12 3A9 9 0 1 0 12 21A9 9 0 1 0 12 3Z", ""),
        ["emoji"] = ("M12 3A9 9 0 1 0 12 21A9 9 0 1 0 12 3ZM8 14C9.6 17 14.4 17 16 14M9 9.3V9.8M15 9.3V9.8", ""),
        ["clipboard"] = ("M8.5 5H6.5A1.3 1.3 0 0 0 5.2 6.3V19.2A1.3 1.3 0 0 0 6.5 20.5H17.5A1.3 1.3 0 0 0 18.8 19.2V6.3A1.3 1.3 0 0 0 17.5 5H15.5M9 3.5H15V6.8H9Z", ""),
        ["quick"] = ("M4 7.5H12M17 7.5H20M4 16.5H7M12 16.5H20M14.5 5A2.5 2.5 0 1 0 14.5 10A2.5 2.5 0 1 0 14.5 5ZM9.5 14A2.5 2.5 0 1 0 9.5 19A2.5 2.5 0 1 0 9.5 14Z", ""),
        ["heart"] = ("M12 20C7 16 3.5 12.8 3.5 8.9A4.6 4.6 0 0 1 12 6.5A4.6 4.6 0 0 1 20.5 8.9C20.5 12.8 17 16 12 20Z", ""),
        ["check"] = ("M4.5 12.5L9.5 17.5L19.5 6.5", ""),
        ["Circle"] = ("M12 4.5A7.5 7.5 0 1 0 12 19.5A7.5 7.5 0 1 0 12 4.5Z", ""),
        ["Triangle"] = ("M12 5L20 18.5H4Z", ""),
        ["Square"] = ("M5 5H19V19H5Z", ""),
        ["Check"] = ("M5 7L12 17L19 7", ""),
        ["Caret"] = ("M5 17L12 7L19 17", ""),
        ["Zed"] = ("M6 6H18L6 18H18", ""),
        ["Left"] = ("M20 12H4M10 6L4 12L10 18", ""),
        ["Right"] = ("M4 12H20M14 6L20 12L14 18", ""),
        ["Up"] = ("M12 20V4M6 10L12 4L18 10", ""),
        ["Down"] = ("M12 4V20M6 14L12 20L18 14", ""),
    };
    static readonly Dictionary<string, (SKPath? Stroke, SKPath? Fill)> Paths = Src.ToDictionary(p => p.Key, p => (Parse(p.Value.Stroke), Parse(p.Value.Fill)));
    static SKPath? Parse(string s) => s.Length == 0 ? null : SKPath.ParseSvgPathData(s) ?? throw new FormatException(s);

    public static IReadOnlyCollection<string> Names => Src.Keys;
    /// <summary>SVG path data of an icon, for other toolkits.</summary>
    public static (string Stroke, string Fill) Data(string name) => Src.GetValueOrDefault(name, Src["app"]);
    public static string Volume(double v) => v <= 0.001 ? "vol0" : v < 0.34 ? "vol1" : v < 0.67 ? "vol2" : "vol3";

    public static void Draw(SKCanvas c, string name, float cx, float cy, float size, SKColor color, float weight = 1.8f)
    {
        if (!Paths.TryGetValue(name, out var p)) p = Paths["app"];
        using var paint = new SKPaint { IsAntialias = true, Color = color, StrokeWidth = weight, StrokeCap = SKStrokeCap.Round, StrokeJoin = SKStrokeJoin.Round };
        c.Save();
        c.Translate(cx - size / 2, cy - size / 2);
        c.Scale(size / 24);
        if (p.Fill is { } f) { paint.Style = SKPaintStyle.StrokeAndFill; paint.StrokeWidth = 0.9f; c.DrawPath(f, paint); paint.StrokeWidth = weight; }
        if (p.Stroke is { } s) { paint.Style = SKPaintStyle.Stroke; c.DrawPath(s, paint); }
        c.Restore();
    }
}
