using SkiaSharp;

namespace PadDraw;

public sealed partial class PadPainter
{
    /// <summary>Frosted glass: shrinks the picture, blurs it there (cheap) and lets drawing stretch it back.</summary>
    public static SKImage Frost(SKBitmap src)
    {
        int w = Math.Max(8, src.Width / 8), h = Math.Max(8, src.Height / 8);
        using var small = src.Resize(new SKImageInfo(w, h, SKColorType.Bgra8888, SKAlphaType.Opaque), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
        using var o = SKSurface.Create(new SKImageInfo(w, h, SKColorType.Bgra8888, SKAlphaType.Opaque));
        using var p = new SKPaint { ImageFilter = SKImageFilter.CreateBlur(3.2f, 3.2f, SKShaderTileMode.Clamp) };
        using var im = SKImage.FromBitmap(small);
        o.Canvas.DrawImage(im, 0, 0, new SKSamplingOptions(SKFilterMode.Linear), p);
        return o.Snapshot();
    }
}
