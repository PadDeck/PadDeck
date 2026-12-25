namespace PadCore;

/// <summary>The page where people can support PadDeck, and when the app may ask.</summary>
public static class Support
{
    public const string Page = "https://taps.so/ibrokhim_ai";
    static readonly TimeSpan Interval = TimeSpan.FromDays(30);

    /// <summary>Not on the first start, once on the second, then every 30 days. A clock set back does not block it for ever.</summary>
    public static bool Due(int opens, DateTime? last, DateTime now) =>
        last is { } l ? now - l >= Interval || l > now.AddDays(1) : opens >= 2;
    /// <summary>Whoever updated from a version without the counter has opened the app before.</summary>
    public static int Next(int saved, bool usedBefore) => Math.Min(Math.Max(saved, usedBefore ? 1 : 0) + 1, 1000);
}
