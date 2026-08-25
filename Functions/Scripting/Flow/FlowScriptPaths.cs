#nullable enable
using System;
using System.IO;
using Luxcinder.Common;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Functions.Scripting.Flow;

public static class FlowScriptPaths
{
    public const string EmbeddedFlowRoot = ContentPathConventions.EmbeddedContentRoot;
    public const string LegacyEmbeddedFlowRoot = "Assets/Flow/";
    public const string OverrideFlowRootDirName = "flow";

    public static string NormalizeFlowRelativePath(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return string.Empty;

        string p = path.Replace('\\', '/').TrimStart('/');
        if (p.StartsWith(EmbeddedFlowRoot, StringComparison.OrdinalIgnoreCase))
            return p[EmbeddedFlowRoot.Length..];
        if (p.StartsWith(LegacyEmbeddedFlowRoot, StringComparison.OrdinalIgnoreCase))
            return p[LegacyEmbeddedFlowRoot.Length..];
        return p;
    }

    public static string ToEmbeddedPath(string flowRelativePath)
    {
        string rel = NormalizeFlowRelativePath(flowRelativePath);
        return EmbeddedFlowRoot + rel;
    }

    public static string ToOverrideAbsolutePath(Mod mod, string flowRelativePath)
    {
        string rel = NormalizeFlowRelativePath(flowRelativePath)
            .Replace('/', Path.DirectorySeparatorChar);
        return Path.Combine(Main.SavePath, "Mods", mod.Name, OverrideFlowRootDirName, rel);
    }
}

