using System.Reflection;
using System.Runtime.CompilerServices;

namespace Check;

static class T
{
    public static int Fails, Count;
    public static void Ok(bool ok, [CallerArgumentExpression(nameof(ok))] string what = "", [CallerFilePath] string f = "", [CallerLineNumber] int line = 0)
    {
        Interlocked.Increment(ref Count);
        if (ok) return;
        if (Interlocked.Increment(ref Fails) <= 40) Console.WriteLine($"  FAIL {Path.GetFileName(f)}:{line}  {what}");
    }
}

static class Program
{
    static int Main(string[] a)
    {
        if (a is ["--shots", var dir, ..]) { Shots.Run(dir); return 0; }
        var tests = Assembly.GetExecutingAssembly().GetTypes().Where(t => t.Name.EndsWith("Tests"))
            .SelectMany(t => t.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.DeclaredOnly)).Where(m => m.GetParameters().Length == 0).ToArray();
        Parallel.ForEach(tests, m =>
        {
            try { m.Invoke(null, null); }
            catch (Exception e) { Interlocked.Increment(ref T.Fails); Console.WriteLine($"  CRASH {m.DeclaringType!.Name}.{m.Name}: {e.InnerException}"); }
        });
        Console.WriteLine($"{tests.Length} tests, {T.Count} checks: {(T.Fails == 0 ? "ALL PASSED" : T.Fails + " FAILED")}");
        return T.Fails == 0 ? 0 : 1;
    }
}
