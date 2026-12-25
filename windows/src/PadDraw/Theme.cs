using PadCore;
using SkiaSharp;

namespace PadDraw;

public enum PadStyle { Fluent, Tomchi, Plitka, Terminal, Rgb, Regulyator, Qogoz }
public enum PadColor { Asl, Okean, Shafaq, Zumrad, Sakura, Neon, Oltin, OqQora }

public static class Styles
{
    /// <summary>The touch areas move together with the design.</summary>
    public static PadLayout Layout(this PadStyle s) => s switch
    {
        PadStyle.Plitka => new() { WideButtons = true, Side = 0.17, Top = 0.24 },
        PadStyle.Rgb => new() { Flipped = true, Top = 0.24, Bottom = 0.18 },
        PadStyle.Regulyator => new() { Side = 0.235 },
        _ => new(),
    };
}

/// <summary>Two-colour gradients (top, bottom) per zone. <c>Asl</c> is each design's own colouring.</summary>
public sealed record Palette(SKColor[] Vol, SKColor[] Bri, SKColor[] Seek, SKColor[] Pick, SKColor[] Rim, bool Light = false, bool Own = false)
{
    public SKColor[] Of(Zone z) => z switch { Zone.Volume => Vol, Zone.Brightness => Bri, Zone.Seek => Seek, _ => Pick };

    static SKColor[] C(params uint[] h) => h.Select(x => new SKColor(0xFF000000 | x)).ToArray();
    static Palette One(uint a, uint b, bool light = false) => new(C(a, b), C(a, b), C(a, b), C(a, b), C(a, b, a), light, true);

    public static Palette For(PadColor p, PadStyle s) => p switch
    {
        PadColor.Okean => new(C(0x3FE0E8, 0x0B5FC4), C(0x9BF2E0, 0x189BB4), C(0xB9F6FF, 0x2E9FE0), C(0x3FD0F0, 0x0B5FC4), C(0x3FE0E8, 0x0B5FC4, 0x9BF2E0, 0x3FE0E8)),
        PadColor.Shafaq => new(C(0xFF8A5C, 0xD6246E), C(0xFFD166, 0xF4743B), C(0xFFC59E, 0xF0527A), C(0xFF8A5C, 0xD6246E), C(0xFFD166, 0xF4743B, 0xD6246E, 0x7A2E9E, 0xFFD166)),
        PadColor.Zumrad => new(C(0x4BE3A0, 0x087F5B), C(0xD3F36B, 0x5C9E1F), C(0xB6FFD8, 0x1FB57A), C(0x3DD594, 0x087F5B), C(0x4BE3A0, 0x087F5B, 0xD3F36B, 0x4BE3A0)),
        PadColor.Sakura => new(C(0xFF9EC7, 0xE0457B), C(0xFFD3B8, 0xF27E93), C(0xFFDCEB, 0xF078A8), C(0xFF8FBD, 0xD93A74), C(0xFF9EC7, 0xFFFFFF, 0xE0457B, 0xFFD3B8, 0xFF9EC7)),
        PadColor.Neon => new(C(0xFF3DF2, 0x7A1CFF), C(0x2BFFF1, 0x0085FF), C(0xC8FF3D, 0x14D98B), C(0xFF3DF2, 0x7A1CFF), C(0xFF3DF2, 0x7A1CFF, 0x2BFFF1, 0xC8FF3D, 0xFF3DF2)),
        PadColor.Oltin => new(C(0xFFE29A, 0xB8791B), C(0xFFF1C9, 0xD9A441), C(0xFFF1C9, 0xD9A441), C(0xE8B04A, 0x9A6210), C(0xFFF1C9, 0xB8791B, 0xFFE29A, 0x8A5A12, 0xFFF1C9)),
        PadColor.OqQora => s == PadStyle.Qogoz ? One(0x3A3A3A, 0x111111) with { Own = false } : One(0xFFFFFF, 0xCCCCCC, true) with { Own = false },
        _ => s switch
        {
            PadStyle.Fluent => One(0x60CDFF, 0x3FB4F0),
            PadStyle.Plitka => new(C(0x1BA1E2, 0x1BA1E2), C(0xF09609, 0xF09609), C(0x00ABA9, 0x00ABA9), C(0xA200FF, 0xA200FF), C(0xFFFFFF, 0xFFFFFF), Own: true),
            PadStyle.Terminal => One(0x4DFF88, 0x2BD765),
            PadStyle.Rgb => new(C(0xFF2D95, 0x7A1CFF), C(0xFFD23F, 0xFF5B2E), C(0x2BFFF1, 0x0085FF), C(0x9B5CFF, 0x3D6BFF), C(0xFF2D55, 0xFFD23F, 0x3DFF8B, 0x2BC8FF, 0x9B5CFF, 0xFF2D55), Own: true),
            PadStyle.Regulyator => One(0xFFB35C, 0xFF6A1F),
            PadStyle.Qogoz => One(0x1A7FD4, 0x005FB8),
            _ => new(C(0x59D9FF, 0x4059FF), C(0xFFCC59, 0xFF734D), C(0x8CFFD9, 0x33B3E6), C(0x59D9FF, 0x4059FF), C(0x32D2FF, 0x3B82FF, 0xAF52DE, 0xFF2D55, 0xFF9500, 0xFFCC00, 0x63E6BE, 0x32D2FF), Own: true),
        },
    };
}

public enum ContentKind { None, Level, Buttons, Seek, Message }
public sealed record Content(ContentKind Kind, Zone Zone = default, double Value = 0, int Index = -1, string Icon = "", string Text = "", bool Ok = true)
{
    public static readonly Content None = new(ContentKind.None);
}

public sealed record ButtonFace(string Icon, string Label, SKImage? Image = null);

/// <summary>Everything the panel shows at one moment.</summary>
public sealed record PadState
{
    public PadStyle Style { get; init; }
    public PadColor Color { get; init; }
    public PadLayout Layout { get; init; } = new();
    public Zone? Active { get; init; }
    public Pt? Finger { get; init; }
    public IReadOnlyList<Pt> Stroke { get; init; } = [];
    public int Highlight { get; init; } = -1;
    public Content Content { get; init; } = Content.None;
    /// <summary>Null: the device cannot be controlled.</summary>
    public double? Volume { get; init; } = 0.72;
    public double? Brightness { get; init; } = 0.55;
    public ButtonFace[] Buttons { get; init; } = [];
    public string DrawHint { get; init; } = "Draw a shape";
    public string VolumeText { get; init; } = "Volume";
    public string BrightnessText { get; init; } = "Brightness";
    public string ForwardText { get; init; } = "Forward";
    public string BackText { get; init; } = "Back";
    public double Time { get; init; }
    /// <summary>Blurred picture of what is behind the panel, stretched over the pad.</summary>
    public SKImage? Backdrop { get; init; }
    public double? Level(Zone z) => z == Zone.Volume ? Volume : Brightness;
}
