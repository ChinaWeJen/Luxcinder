using System;

namespace Luxcinder.Editor.Services;

public static class FlowPaths
{
    public static string NormalizeFlowRelativePath(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return string.Empty;

        string p = path.Replace('\\', '/').TrimStart('/');
        const string embeddedRoot = "Assets/Flow/";
        if (p.StartsWith(embeddedRoot, StringComparison.OrdinalIgnoreCase))
            return p[embeddedRoot.Length..];
        return p;
    }
}

