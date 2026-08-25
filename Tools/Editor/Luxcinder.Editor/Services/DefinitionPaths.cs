using System;

namespace Luxcinder.Editor.Services;

public static class DefinitionPaths
{
    public static string NormalizeDefsRelativePath(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return string.Empty;

        string p = path.Replace('\\', '/').TrimStart('/');
        const string embeddedRoot = "Content/";
        if (p.StartsWith(embeddedRoot, StringComparison.OrdinalIgnoreCase))
            return p[embeddedRoot.Length..];
        const string legacyEmbeddedRoot = "Assets/Defs/";
        if (p.StartsWith(legacyEmbeddedRoot, StringComparison.OrdinalIgnoreCase))
            return p[legacyEmbeddedRoot.Length..];
        return p;
    }
}
