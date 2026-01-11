using System;
using System.IO;

namespace Luxcinder.Editor.Services;

public static class RepoLocator
{
    public static string? TryFindRepoRoot(string startPath)
    {
        string? dir = startPath;
        if (string.IsNullOrWhiteSpace(dir))
            dir = Environment.CurrentDirectory;

        dir = Path.GetFullPath(dir);
        if (File.Exists(dir))
            dir = Path.GetDirectoryName(dir);

        while (!string.IsNullOrWhiteSpace(dir))
        {
            if (File.Exists(Path.Combine(dir, "tmodproject.json")))
                return dir;

            string? parent = Path.GetDirectoryName(dir);
            if (string.Equals(parent, dir, StringComparison.OrdinalIgnoreCase))
                break;
            dir = parent;
        }

        return null;
    }
}

