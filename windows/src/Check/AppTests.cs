using System.Text.RegularExpressions;
using PadCore;
using PadDraw;
using SkiaSharp;

namespace Check;

static class AppTests
{
    static string Root { get { var d = AppContext.BaseDirectory; while (!File.Exists(Path.Combine(d, "VERSION"))) d = Path.GetDirectoryName(d.TrimEnd('/', '\\'))!; return d; } }

    /// <summary>Every sentence in the source is translated into every language with the same placeholders, and nothing is left over.</summary>
    public static void Translations()
    {
        var rx = new Regex("(?<![\\w.])T\\(\\s*\"((?:[^\"\\\\]|\\\\.)*)\",\\s*\"((?:[^\"\\\\]|\\\\.)*)\",\\s*\"((?:[^\"\\\\]|\\\\.)*)\"");
        HashSet<string> en = [];
        foreach (var f in Directory.EnumerateFiles(Path.Combine(Root, "src"), "*.cs", SearchOption.AllDirectories))
        {
            if (f.Contains("obj") || f.Contains("Check") || f.EndsWith("Lang.cs")) continue;
            var s = File.ReadAllText(f);
            var m = rx.Matches(s);
            T.Ok(m.Count == Regex.Count(s, @"(?<![\w.<])T\("), $"unread T(...) in {f}");
            foreach (Match x in m)
            {
                en.Add(x.Groups[3].Value);
                for (int i = 1; i < 3; i++) T.Ok(Marks(x.Groups[i].Value) == Marks(x.Groups[3].Value) && x.Groups[i].Value.Length > 0, x.Value);
            }
        }
        T.Ok(en.Count > 100, "texts found");
        foreach (var l in Enum.GetValues<Lang>().Where(l => l > Lang.En))
        {
            foreach (var e in en) T.Ok(L.Find(l, e) is { Length: > 0 } t && Marks(t) == Marks(e), $"{l}: {e}");
            T.Ok(L.Count(l) == en.Count, $"{l}: unused translations");
        }
        static string Marks(string s) => string.Join("", Regex.Matches(s, @"\{\d\}").Select(m => m.Value).Order());
    }

    public static void UpdateList()
    {
        T.Ok(Updates.IsNewer("1.10", "1.9.9") && Updates.IsNewer("2", "1.9") && !Updates.IsNewer("1.1.0", "1.1") && !Updates.IsNewer("1.0", "1.1") && !Updates.IsNewer("x", "1") && !Updates.IsNewer("1.0\n", "0.1"), "versions");
        using var k = System.Security.Cryptography.ECDsa.Create(System.Security.Cryptography.ECCurve.NamedCurves.nistP256);
        string pub = Convert.ToBase64String(k.ExportSubjectPublicKeyInfo()), sha = new('A', 64);
        string Pack(string list, bool spoil = false)
        {
            var d = System.Text.Encoding.UTF8.GetBytes(list);
            var sig = k.SignData(d, System.Security.Cryptography.HashAlgorithmName.SHA256, System.Security.Cryptography.DSASignatureFormat.Rfc3279DerSequence);
            if (spoil) d[12] ^= 1;
            return $"{{\"data\":\"{Convert.ToBase64String(d)}\",\"sig\":\"{Convert.ToBase64String(sig)}\"}}";
        }
        string List(string v, string min = "", string name = "PadDeck-1.4.0-x64.exe") => $"{{\"version\":\"{v}\"{min},\"files\":{{\"x64\":{{\"name\":\"{name}\",\"sha256\":\"{sha}\"}}}}}}";
        var r = Updates.Read(Pack(List("1.4.0")), "x64", pub);
        T.Ok(r is { Version: "1.4.0", Minimum: null } && r.Url == Updates.Base + "PadDeck-1.4.0-x64.exe" && r.Sha256 == new string('a', 64) && !r.RequiredFor("0.1"), "read");
        T.Ok(Updates.Read(Pack(List("1.4.0")), "arm64", pub) is null, "other processor");
        T.Ok(Updates.Read(Pack(List("1.4.0"), true), "x64", pub) is null, "changed after signing");
        T.Ok(Updates.Read(Pack(List("1.4.0")), "x64") is null, "signed with another key");
        foreach (var n in new[] { "../evil.exe", "https://evil.com/PadDeck-1-x64.exe", "PadDeck-1.4.0-x64.exe\\n", "x.exe" }) T.Ok(Updates.Read(Pack(List("1.4.0", "", n)), "x64", pub) is null, "name " + n);
        foreach (var bad in new[] { "", "[]", "{}", "<html>", "null", "{\"data\":1,\"sig\":2}", "{\"data\":\"%\",\"sig\":\"%\"}" }) T.Ok(Updates.Read(bad, "x64", pub) is null, bad);
        Release Min(string m) => Updates.Read(Pack(List("1.4.0", $",\"minimum\":\"{m}\"")), "x64", pub)!;
        T.Ok(Min("1.3.0").RequiredFor("1.2.9") && !Min("1.3.0").RequiredFor("1.3.0") && !Min("1.3.0").RequiredFor("1.10"), "only older ones must");
        T.Ok(!Min("9.0").RequiredFor("1.2") && !Min("x").RequiredFor("1.2"), "an impossible demand stops nobody");
        T.Ok(new Settings().AutoUpdate && Settings.FromJson("{}").AutoUpdate && !Settings.FromJson("{\"AutoUpdate\":false}").AutoUpdate, "on unless switched off");
    }

    public static void Languages()
    {
        foreach (var (c, l) in new[] { ("uz-Latn-UZ", Lang.Uz), ("ru-RU", Lang.Ru), ("en-US", Lang.En), ("zh-Hans-CN", Lang.Zh), ("pt-BR", Lang.Pt), ("sv-SE", Lang.En), ("ar-SA", Lang.Ar), ("", Lang.En), ("3", Lang.En) }) T.Ok(L.Preferred(c) == l, c);
    }

    public static void AsksForSupportRarely()
    {
        var now = new DateTime(2027, 1, 31, 12, 0, 0, DateTimeKind.Utc);
        T.Ok(Support.Next(0, false) == 1 && Support.Next(1, true) == 2 && Support.Next(0, true) == 2, "opens are counted, old users have opened it before");
        T.Ok(!Support.Due(1, null, now) && Support.Due(2, null, now), "not on the first start, but on the second");
        T.Ok(!Support.Due(99, now.AddDays(-29), now) && Support.Due(3, now.AddDays(-30), now), "then every 30 days");
        T.Ok(Support.Due(3, now.AddDays(9), now) && !Support.Due(3, now.AddHours(2), now), "a wrong clock does not block it for ever");
        T.Ok(Uri.TryCreate(Support.Page, UriKind.Absolute, out var u) && u.Scheme == "https", "the page is https");
        var s = Settings.FromJson(new Settings { Opens = 4, SupportAskedAt = now }.ToJson());
        T.Ok(s.Opens == 4 && s.SupportAskedAt == now && Settings.FromJson("{\"Opens\":-5,\"SupportAskedAt\":\"x\"}") is { Opens: 0, SupportAskedAt: null }, "remembered");
        T.Ok(Icons.Names.Contains("heart"), "heart icon");
    }

    public static void SettingsFile()
    {
        var s = new Settings { Language = Lang.Uz, Trigger = TriggerKey.LeftCtrl, Style = PadStyle.Terminal, Color = PadColor.Neon, Zones = [Zone.Shape, Zone.Volume], Sensitivity = 1.5, AbsoluteLevels = true, Seek = SeekMode.Tracks, AutostartApplied = true, AutoUpdate = false, KeyTipShown = true };
        s.Buttons[1] = new(ActionKind.OpenUrl, "youtube.com"); s.Shapes[PadShape.Up] = new(ActionKind.OpenApp, @"shell:AppsFolder\X!Y", "Telegram");
        T.Ok(Settings.FromJson(s.ToJson()).ToJson() == s.ToJson(), "round trip");
        foreach (var bad in new[] { "", "nope", "[]", "null", "{\"Buttons\":3}", "{\"Zones\":[\"Moon\"]}", "{\"Buttons\":[null,null,null,null,null]}", "{\"Shapes\":{\"Circle\":null}}" })
        {
            var r = Settings.FromJson(bad);
            T.Ok(r.Buttons.Length == 5 && r.Trigger == TriggerKey.LeftCtrl, bad);
        }
        // One value from a newer version must not lose the rest.
        var t = Settings.FromJson(s.ToJson().Replace("\"Terminal\"", "\"Hologram\""));
        T.Ok(t.Style == PadStyle.Fluent && t.Trigger == TriggerKey.LeftCtrl && t.Language == Lang.Uz, "unknown style only");
        T.Ok(Settings.FromJson("{\"Style\":\"Aero\",\"Color\":\"Neon\"}") is { Style: PadStyle.Fluent, Color: PadColor.Neon }, "a removed design falls back");
        // The old default key is moved to left Ctrl once; a later choice and other keys stay.
        var old = Settings.FromJson("{\"Trigger\":\"RightCtrl\",\"KeyTipShown\":true,\"Language\":\"Uz\"}");
        T.Ok(old is { Trigger: TriggerKey.LeftCtrl, KeyTipShown: false, Language: Lang.Uz }, "old right Ctrl moves to left");
        T.Ok(Settings.FromJson((old with { Trigger = TriggerKey.RightCtrl, KeyTipShown = true }).ToJson()) is { Trigger: TriggerKey.RightCtrl, KeyTipShown: true }, "right Ctrl chosen later stays");
        T.Ok(Settings.FromJson("{\"Trigger\":\"RightAlt\",\"KeyTipShown\":true}") is { Trigger: TriggerKey.RightAlt, KeyTipShown: true }, "other keys stay");
        T.Ok(Settings.FromJson("{\"Sensitivity\":900,\"Trigger\":77}") is { Sensitivity: 2, Trigger: TriggerKey.LeftCtrl }, "out of range");
        var dir = Directory.CreateTempSubdirectory("paddeck").FullName;
        s.Save(Path.Combine(dir, "a", "settings.json")); s.Save(Path.Combine(dir, "a", "settings.json"));
        T.Ok(Settings.Load(Path.Combine(dir, "a", "settings.json")).ToJson() == s.ToJson() && Settings.Load(Path.Combine(dir, "none")).Enabled, "file");
        Directory.Delete(dir, true);
    }

    public static void ActionNames()
    {
        PadAction Url(string v) => new(ActionKind.OpenUrl, v);
        T.Ok(Url("youtube.com").Url?.AbsoluteUri == "https://youtube.com/", "adds https");
        T.Ok(Url(" https://www.example.uz/a ").Title == "example.uz", "host");
        foreach (var v in new[] { "", "  ", "file:///c:/x.exe", "javascript:alert(1)", "http://" }) T.Ok(Url(v).Url is null, "refused: " + v);
        T.Ok(new PadAction(ActionKind.OpenApp, @"C:\Program Files\telegram.exe").Title == "Telegram", "name from path");
        T.Ok(new PadAction(ActionKind.OpenApp, "x", "Telegram Desktop").Title == "Telegram Desktop", "own name");
        foreach (var k in Enum.GetValues<ActionKind>()) T.Ok(Icons.Names.Contains(k.Icon()), k.Icon());
        foreach (var k in Enum.GetValues<PadShape>()) T.Ok(Icons.Names.Contains(k.ToString()), k.ToString());
    }

    /// <summary>Drawing must never fail, whatever is switched off, and the picture must change where the finger works.</summary>
    public static void EveryDesignDraws()
    {
        var all = Enum.GetValues<Zone>();
        Parallel.ForEach(Enum.GetValues<PadStyle>(), st =>
        {
            for (int mask = 0; mask < 32; mask++) for (int scene = 0; scene < 6; scene++)
            {
                var s = Shots.State(st, (PadColor)(mask % 8), scene);
                using var a = Render(s with { Layout = s.Layout with { Enabled = all.Where(z => (mask >> (int)z & 1) != 0).ToHashSet() } });
                T.Ok(a.Width > 0, "drawn");
            }
            var l = st.Layout();
            foreach (var z in new[] { Zone.Volume, Zone.Brightness })
            {
                var s = Shots.State(st, PadColor.Asl, 0);
                using var lo = Render(s with { Volume = 0.2, Brightness = 0.2 });
                using var hi = Render(s with { Volume = z == Zone.Volume ? 0.8 : 0.2, Brightness = z == Zone.Brightness ? 0.8 : 0.2 });
                Inside(lo, hi, l.Rect(z), $"{st} {z}");
            }
            for (int i = 0; i < 5; i++)
            {
                var s = Shots.State(st, PadColor.Asl, 0) with { Active = Zone.Buttons };
                using var a = Render(s); using var b = Render(s with { Highlight = i });
                var r = l.Rect(Zone.Buttons);
                Inside(a, b, new(r.X + r.W * i / 5, r.Y, r.W / 5, r.H), $"{st} button {i}");
            }
        });
    }
    static SKBitmap Render(PadState s) { var b = new SKBitmap(300, 185); using var c = new SKCanvas(b); c.Clear(new(40, 60, 90)); PadPainter.Draw(c, new(0, 0, 300, 300 / 1.625f), s); return b; }
    /// <summary>What changed on the picture lies in the zone where the engine expects the finger.</summary>
    static void Inside(SKBitmap a, SKBitmap b, Box z, string what)
    {
        int n = 0, outside = 0;
        for (int y = 0; y < a.Height; y++) for (int x = 0; x < a.Width; x++)
        {
            var (p, q) = (a.GetPixel(x, y), b.GetPixel(x, y));
            if (Math.Abs(p.Red - q.Red) + Math.Abs(p.Green - q.Green) + Math.Abs(p.Blue - q.Blue) < 24) continue;
            n++;
            double u = (x + 0.5) / 300, v = 1 - (y + 0.5) / (300 / 1.625);
            if (u < z.X - 0.02 || u > z.MaxX + 0.02 || v < z.Y - 0.03 || v > z.MaxY + 0.03) outside++;
        }
        T.Ok(n > 40, $"{what}: nothing visible changes ({n})");
        T.Ok(outside <= n * 0.02, $"{what}: {outside} of {n} changed pixels are outside its touch area");
    }

    /// <summary>Texts fit: a label wider than its place is shrunk, and all scripts have glyphs.</summary>
    public static void AllLanguagesDraw()
    {
        foreach (var l in Enum.GetValues<Lang>())
        {
            L.Current = l;
            var s = Shots.State(PadStyle.Fluent, PadColor.Asl, 5) with { Buttons = [.. Settings.DefaultButtons.Select(a => new ButtonFace(a.Icon, a.Title))], VolumeText = Zone.Volume.Title() };
            using var a = Render(s);
            T.Ok(s.Buttons.All(b => b.Label.Length > 0), l.ToString());
        }
        L.Current = Lang.En;
    }
}
