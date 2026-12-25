using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace PadCore;

/// <summary>A published version. <see cref="Minimum"/>: anything older must update before it goes on working.</summary>
public sealed record Release(string Version, string? Minimum, string Url, string Sha256)
{
    /// <summary>A demand higher than the release itself could never be met, so it is ignored.</summary>
    public bool RequiredFor(string current) => Minimum is { } m && Updates.IsNewer(m, current) && !Updates.IsNewer(m, Version);
}

/// <summary>
/// update.json is {"data": base64 of the list, "sig": signature of the list}. The list names the files and their SHA-256,
/// so nothing that was not signed with our key is ever started, whoever controls the network or the download page.
/// </summary>
public static partial class Updates
{
    public const string Base = "https://github.com/PadDeck/PadDeck/releases/download/windows/";
    public const string Page = "https://github.com/PadDeck/PadDeck/releases/tag/windows";
    public const string Key = "MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAERPcXNf4H7oJvVSCJQ/yw+YYUQgu7ZVR94RZH+LkuIqDcD+kkK7G/UjR+vDJGI0TyikRg1nmj1CJyzTgAFggEEg==";

    [GeneratedRegex(@"^\d{1,6}(\.\d{1,6}){0,3}\z")] private static partial Regex Number();
    [GeneratedRegex(@"^PadDeck-[0-9.]+-(x64|arm64)\.exe\z")] private static partial Regex FileName();

    static int[]? Parts(string? v) => v != null && Number().IsMatch(v) ? [.. v.Split('.').Select(int.Parse)] : null;
    public static bool IsNewer(string a, string b)
    {
        if (Parts(a) is not { } x || Parts(b) is not { } y) return false;
        for (int i = 0; i < Math.Max(x.Length, y.Length); i++)
        {
            int p = i < x.Length ? x[i] : 0, q = i < y.Length ? y[i] : 0;
            if (p != q) return p > q;
        }
        return false;
    }

    public static bool Signed(byte[] data, byte[] sig, string key)
    {
        using var e = ECDsa.Create();
        try { e.ImportSubjectPublicKeyInfo(Convert.FromBase64String(key), out _); return e.VerifyData(data, sig, HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence); }
        catch (CryptographicException) { return false; }
    }

    /// <summary>Null when the file is damaged, not ours, or has nothing for this processor.</summary>
    public static Release? Read(string json, string arch, string key = Key)
    {
        try
        {
            using var outer = JsonDocument.Parse(json);
            var data = outer.RootElement.GetProperty("data").GetBytesFromBase64();
            if (!Signed(data, outer.RootElement.GetProperty("sig").GetBytesFromBase64(), key)) return null;
            using var d = JsonDocument.Parse(Encoding.UTF8.GetString(data));
            var r = d.RootElement;
            string version = r.GetProperty("version").GetString()!;
            var f = r.GetProperty("files").GetProperty(arch);
            string name = f.GetProperty("name").GetString()!, sha = f.GetProperty("sha256").GetString()!;
            if (Parts(version) is null || !FileName().IsMatch(name) || sha.Length != 64) return null;
            return new(version, r.TryGetProperty("minimum", out var m) ? m.GetString() : null, Base + name, sha.ToLowerInvariant());
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or FormatException) { return null; }
    }
}
