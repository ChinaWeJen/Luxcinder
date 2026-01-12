using System;

namespace Luxcinder.Editor.Services;

public static class DefsPaths
{
    public static string NormalizeDefsRelativePath(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return string.Empty;

        string p = path.Replace('\\', '/').TrimStart('/');
        const string embeddedRoot = "Assets/Defs/";
        if (p.StartsWith(embeddedRoot, StringComparison.OrdinalIgnoreCase))
            return p[embeddedRoot.Length..];
        return p;
    }
}

