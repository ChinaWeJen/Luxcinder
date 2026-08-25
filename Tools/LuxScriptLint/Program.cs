#nullable enable
using System.Text;
using Luxcinder.Functions.Scripting.LuxScript;

namespace Luxcinder.Tools.LuxScriptLint;

internal static class Program
{
    public static int Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;

        List<string> paths = ResolvePaths(args);
        if (paths.Count == 0)
        {
            Console.Error.WriteLine("No .luxscript files found.");
            return 2;
        }

        int failed = 0;
        foreach (string path in paths)
        {
            string text;
            try
            {
                text = File.ReadAllText(path, Encoding.UTF8);
            }
            catch (Exception ex)
            {
                failed++;
                Console.Error.WriteLine($"[IO] {path}: {ex.GetType().Name}: {ex.Message}");
                continue;
            }

            LuxScriptScript script;
            try
            {
                script = LuxScriptParser.Parse(path, text);
            }
            catch (Exception ex)
            {
                failed++;
                Console.Error.WriteLine($"[Parse] {path}: {ex.GetType().Name}: {ex.Message}");
                continue;
            }

            if (!LuxScriptValidator.TryValidate(script, out string? error, out List<string> warnings))
            {
                failed++;
                Console.Error.WriteLine($"[Validate] {path}: {error}");
                continue;
            }

            if (warnings.Count > 0)
                Console.WriteLine($"[Warn] {path}: {warnings.Count} warning(s)");
            else
                Console.WriteLine($"[OK] {path}");
        }

        if (failed > 0)
        {
            Console.Error.WriteLine($"Failed: {failed} file(s)");
            return 1;
        }

        return 0;
    }

    private static List<string> ResolvePaths(string[] args)
    {
        var results = new List<string>();

        if (args.Length == 0)
        {
            string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));
            string content = Path.Combine(root, "Content");
            if (!Directory.Exists(content))
                return results;

            results.AddRange(Directory.EnumerateFiles(content, "*.luxscript", SearchOption.AllDirectories));
            results.Sort(StringComparer.OrdinalIgnoreCase);
            return results;
        }

        foreach (string raw in args)
        {
            string a = (raw ?? string.Empty).Trim().Trim('"');
            if (a.Length == 0)
                continue;

            string full = Path.GetFullPath(a);
            if (Directory.Exists(full))
            {
                results.AddRange(Directory.EnumerateFiles(full, "*.luxscript", SearchOption.AllDirectories));
                continue;
            }

            if (File.Exists(full))
            {
                results.Add(full);
                continue;
            }
        }

        results.Sort(StringComparer.OrdinalIgnoreCase);
        return results;
    }
}
