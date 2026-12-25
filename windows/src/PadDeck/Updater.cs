using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Windows.Threading;
using Microsoft.Win32;
using PadCore;
using static PadDraw.L;

namespace PadDeck;

enum UpdateStep { Idle, Checking, UpToDate, Available, Working, Failed }

/// <summary>
/// Keeps the app current. An ordinary version is put in place while nobody is using the PC; a required one at once,
/// whatever the settings say. The program is one file that it keeps reading while it runs, so it must not be touched before
/// the program has ended: the downloaded copy waits for that, puts itself in place and starts from there.
/// </summary>
sealed class Updater
{
    enum Fault { Network, Damaged, Place }
    sealed class Failure(Fault f) : Exception { public readonly Fault Fault = f; }

    /// <summary>False for a copy somebody built: it is never replaced without a click.</summary>
#if OFFICIAL
    public bool Official = true;
#else
    public bool Official = false;
#endif
    public const double QuietAfter = 60;
    static readonly HttpClient http = MakeClient();
    static HttpClient MakeClient() { var h = new HttpClient { Timeout = TimeSpan.FromMinutes(15) }; h.DefaultRequestHeaders.UserAgent.ParseAdd("PadDeck"); return h; }

    // Replaced in tests.
    public string Key = Updates.Key;
    public Func<string, Task<Stream>> Get = u => http.GetStreamAsync(u);
    public Func<double> Idle = IdleSeconds;

    readonly Controller c;
    readonly Func<bool> windowOpen;
    readonly Action quit;
    readonly List<DispatcherTimer> timers = [];
    string? skipped;
    double first = 8;
    /// <summary>The last attempt could not replace the file; trying again by itself would only restart the app over and over.</summary>
    public bool Stuck;

    public UpdateStep Step { get; private set; }
    public Release? Next { get; private set; }
    public string Problem { get; private set; } = "";
    public bool Blocked => c.Blocked;
    public event Action? Changed;
    /// <summary>The app cannot go on and cannot update by itself: the user has to see why.</summary>
    public event Action? Stopped;

    public Updater(Controller controller, Func<bool> anyWindow, Action shutdown) { c = controller; windowOpen = anyWindow; quit = shutdown; }

    static string Exe => Environment.ProcessPath!;
    static string Helper => Path.Combine(Path.GetDirectoryName(Exe)!, "PadDeck-update.exe");
    static string Arch => RuntimeInformation.ProcessArchitecture == Architecture.Arm64 ? "arm64" : "x64";

    public void Start()
    {
        void Every(double seconds, Action f, bool once = false)
        {
            var t = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(seconds) };
            t.Tick += (_, _) => { if (once) t.Stop(); f(); };
            t.Start(); timers.Add(t);
        }
        Every(first, () => _ = Check(true), once: true);
        Every(6 * 3600, () => _ = Check(true));
        Every(60, Tick);
    }

    void Set(UpdateStep s, Release? r = null, string problem = "") { Step = s; Next = r; Problem = problem; Changed?.Invoke(); }
    void Block(bool on) { if (c.Blocked == on) return; c.Blocked = on; Changed?.Invoke(); if (on) Stopped?.Invoke(); }

    public async Task Check(bool quiet)
    {
        if (Step is UpdateStep.Checking or UpdateStep.Working) return;
        var before = (Step, Next, Problem);
        if (!quiet) Set(UpdateStep.Checking);
        try
        {
            string text;
            using (var limit = new CancellationTokenSource(TimeSpan.FromSeconds(20)))
            {
                await using var s = await Get(Updates.Base + "update.json").WaitAsync(limit.Token);
                using var r = new StreamReader(s);
                text = await r.ReadToEndAsync(limit.Token);
            }
            skipped = null;
            var next = Updates.Read(text, Arch, Key) ?? throw new Failure(Fault.Damaged);
            if (Step == UpdateStep.Working) return;
            if (!Updates.IsNewer(next.Version, App.Version)) { Set(UpdateStep.UpToDate); Block(false); return; }
            Set(UpdateStep.Available, next);
            if (!next.RequiredFor(App.Version)) Block(false); else if (!Official) Block(true);
            Tick();
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException or IOException or Failure)
        {
            if (Step == UpdateStep.Working) return;
            if (quiet) Set(before.Step, before.Next, before.Problem); else Set(UpdateStep.Failed, null, Words(e));
        }
    }

    /// <summary>Every minute: may the waiting version go in now?</summary>
    public void Tick()
    {
        if (!Official || Step != UpdateStep.Available || Next is not { } r || r.Version == skipped || c.IsOpen) return;
        if (Stuck)
        {
            if (r.RequiredFor(App.Version)) { Set(UpdateStep.Failed, r, Words(new Failure(Fault.Place))); Block(true); }
            return;
        }
        if (r.RequiredFor(App.Version) || c.Settings.AutoUpdate && !windowOpen() && Idle() >= QuietAfter) _ = Install(r, auto: true);
    }

    public async Task Install(Release r, bool auto = false)
    {
        if (Step == UpdateStep.Working) return;
        Set(UpdateStep.Working, r);
        bool must = r.RequiredFor(App.Version);
        try
        {
            await Download(r);
            // An automatic update never interrupts: the panel or the settings are closed first.
            while (auto && (c.IsOpen || !must && windowOpen())) await Task.Delay(1000);
            try { File.Move(Exe + ".new", Helper, true); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { throw new Failure(Fault.Place); }
            var start = new ProcessStartInfo(Helper) { UseShellExecute = false };
            foreach (var x in new[] { "--replace", Environment.ProcessId.ToString(), Exe, auto ? "--background" : "--open" }) start.ArgumentList.Add(x);
            Process.Start(start);
            quit();
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException or IOException or UnauthorizedAccessException or Failure or System.ComponentModel.Win32Exception)
        {
            var f = Kind(e);
            try { File.Delete(Exe + ".new"); } catch (Exception x) when (x is IOException or UnauthorizedAccessException) { }
            if (!auto) { Set(UpdateStep.Failed, r, Words(e)); return; }
            // A required one is tried again every minute while the network is down. If the published file itself is bad, nobody is stopped.
            if (!must || f != Fault.Network) skipped = r.Version;
            if (must && f == Fault.Place) { Set(UpdateStep.Failed, r, Words(e)); Block(true); } else Set(UpdateStep.Available, r);
        }
    }

    async Task Download(Release r)
    {
        FileStream file;
        try { file = new(Exe + ".new", FileMode.Create, FileAccess.Write, FileShare.None, 1 << 16, true); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { throw new Failure(Fault.Place); }
        using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        await using (file)
        {
            await using var s = await Get(r.Url);
            var b = new byte[1 << 16];
            long total = 0;
            for (int n; (n = await s.ReadAsync(b).AsTask().WaitAsync(TimeSpan.FromMinutes(1))) > 0;)
            {
                if ((total += n) > 500_000_000) throw new Failure(Fault.Damaged);
                sha.AppendData(b, 0, n);
                await file.WriteAsync(b.AsMemory(0, n));
            }
        }
        if (Convert.ToHexStringLower(sha.GetHashAndReset()) != r.Sha256) throw new Failure(Fault.Damaged);
    }

    static void WaitFor(string id)
    {
        if (!int.TryParse(id, out int n)) return;
        try { using var p = Process.GetProcessById(n); p.WaitForExit(60_000); } catch (Exception e) when (e is ArgumentException or InvalidOperationException) { }
    }

    /// <summary>Runs in the downloaded copy: `--replace pid target how`. The target is changed in one step, so there is always a working file.</summary>
    public static int Replace(string pid, string target, string how)
    {
        WaitFor(pid);
        bool done = false;
        try
        {
            File.Copy(Exe, target + ".new", true);
            // A virus scanner may hold the old file for a moment.
            for (int i = 0; i < 40 && !done; i++)
                try { File.Move(target + ".new", target, true); done = true; } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Thread.Sleep(500); }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        var start = new ProcessStartInfo(target) { UseShellExecute = false };
        foreach (var x in new[] { "--after", Environment.ProcessId.ToString(), how }) start.ArgumentList.Add(x);
        if (!done) start.ArgumentList.Add("--update-failed");
        Process.Start(start);
        return done ? 0 : 1;
    }

    /// <summary>First thing in a freshly updated copy: wait for the helper to end, then remove it.</summary>
    public static void Finish(string[] args)
    {
        int i = Array.IndexOf(args, "--after");
        if (i >= 0 && i + 1 < args.Length) WaitFor(args[i + 1]);
    }
    public static void Tidy()
    {
        foreach (var f in new[] { Helper, Exe + ".new" })
            for (int i = 0; i < 20 && File.Exists(f); i++)
                try { File.Delete(f); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Thread.Sleep(100); }
        // "Installed apps" in Windows should show the version that is really there.
        if (!Autostart.Installed()) return;
        using var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\{6E0B2B0C-6B7B-4D7C-9C35-0B1B8B0C7D11}_is1", true);
        if (k?.GetValue("DisplayVersion") is string s && s != App.Version) k.SetValue("DisplayVersion", App.Version);
    }

    static Fault Kind(Exception e) => e is Failure f ? f.Fault : e is UnauthorizedAccessException or System.ComponentModel.Win32Exception ? Fault.Place : Fault.Network;
    static string Words(Exception e) => Kind(e) switch
    {
        Fault.Network => T("Internetga ulanib bo‘lmadi", "Нет связи с сервером", "Couldn’t connect"),
        Fault.Damaged => T("Yuklangan fayl buzuq", "Загруженный файл повреждён", "The download is damaged"),
        _ => T("Bu papkadagi faylni almashtirib bo‘lmadi. O‘rnatuvchini GitHub’dan yuklang.", "Не удалось заменить файл в этой папке. Скачайте установщик с GitHub.", "The file in this folder couldn’t be replaced. Download the installer from GitHub."),
    };

    [StructLayout(LayoutKind.Sequential)] struct LASTINPUTINFO { public uint cbSize, dwTime; }
    [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LASTINPUTINFO i);
    static double IdleSeconds()
    {
        var i = new LASTINPUTINFO { cbSize = 8 };
        return GetLastInputInfo(ref i) ? unchecked((uint)Environment.TickCount - i.dwTime) / 1000.0 : 0;
    }

    /// <summary>For pictures of the windows.</summary>
    internal void Pretend(UpdateStep s, Release? r, string problem = "") => Set(s, r, problem);

    /// <summary>
    /// `--update-test next.exe mode`: the whole path on a real PC with a list signed by a key made on the spot.
    /// Harmless outside tests: whoever can start programs here needs no help from us.
    /// </summary>
    public void Rehearse(string next, string mode)
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        Key = Convert.ToBase64String(key.ExportSubjectPublicKeyInfo());
        string sha = Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(next)));
        if (mode == "damaged") sha = new string('0', 64);
        string list = $$$$"""{"version":"9.9.9"{{{{(mode.StartsWith("required") ? ",\"minimum\":\"9.9.9\"" : "")}}}},"files":{"{{{{Arch}}}}":{"name":"PadDeck-9.9.9-{{{{Arch}}}}.exe","sha256":"{{{{sha}}}}"}}}""";
        var data = System.Text.Encoding.UTF8.GetBytes(list);
        var sig = key.SignData(data, HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence);
        var json = $$"""{"data":"{{Convert.ToBase64String(data)}}","sig":"{{Convert.ToBase64String(sig)}}"}""";
        if (mode == "forged") Key = Updates.Key;
        if (mode.EndsWith("source")) Official = false;
        Get = u => Task.FromResult<Stream>(u.EndsWith(".json") ? new MemoryStream(System.Text.Encoding.UTF8.GetBytes(json)) : File.OpenRead(next));
        first = 2;
        double idle = mode is "busy" or "required" ? 0 : 999;
        Idle = () => idle;
        Stuck = mode == "required-stuck";
    }
}
