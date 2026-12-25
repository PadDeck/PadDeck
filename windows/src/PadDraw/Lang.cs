using System.Globalization;
using System.Reflection;
using System.Text.Json;

namespace PadDraw;

public enum Lang { Uz, Ru, En, Tr, Kk, Es, De, Fr, Pt, It, Zh, Ja, Ko, Ar, Hi }

/// <summary>Uzbek, Russian and English live next to the code; the rest is in Strings.json, keyed by the English text.</summary>
public static class L
{
    public static Lang Current = Lang.En;
    static readonly Dictionary<string, Dictionary<string, string>> Table = Load();

    static Dictionary<string, Dictionary<string, string>> Load()
    {
        using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Strings.json")!;
        return JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, string>>>(s)!;
    }
    public static string? Find(Lang l, string en) => Table.TryGetValue(l.ToString().ToLowerInvariant(), out var d) && d.TryGetValue(en, out var v) ? v : null;

    public static int Count(Lang l) => Table.TryGetValue(l.ToString().ToLowerInvariant(), out var d) ? d.Count : 0;

    public static string T(string uz, string ru, string en, params object[] args)
    {
        string s = Current switch { Lang.Uz => uz, Lang.Ru => ru, Lang.En => en, _ => Find(Current, en) ?? en };
        for (int i = 0; i < args.Length; i++) s = s.Replace("{" + i + "}", args[i].ToString());
        return s;
    }

    public static bool RightToLeft => Current == Lang.Ar;
    public static string Title(Lang l) => l switch
    {
        Lang.Uz => "O‘zbekcha", Lang.Ru => "Русский", Lang.En => "English", Lang.Tr => "Türkçe", Lang.Kk => "Қазақша", Lang.Es => "Español", Lang.De => "Deutsch",
        Lang.Fr => "Français", Lang.Pt => "Português", Lang.It => "Italiano", Lang.Zh => "简体中文", Lang.Ja => "日本語", Lang.Ko => "한국어", Lang.Ar => "العربية", _ => "हिन्दी",
    };
    /// <summary>The language Windows itself is shown in, English when we do not have it.</summary>
    public static Lang Preferred(string? culture = null) =>
        Enum.TryParse<Lang>((culture ?? CultureInfo.CurrentUICulture.Name).Split('-', '_')[0], true, out var l) && Enum.IsDefined(l) && !int.TryParse(culture, out _) ? l : Lang.En;
}
