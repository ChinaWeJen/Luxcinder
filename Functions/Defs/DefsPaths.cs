#nullable enable
using System;
using System.IO;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Functions.Defs;

public static class DefsPaths
{
    public const string EmbeddedDefsRoot = "Assets/Defs/";
    public const string OverrideDefsRootDirName = "defs";

    public static string NormalizeDefsRelativePath(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return string.Empty;

        string p = path.Replace('\\', '/').TrimStart('/');
        if (p.StartsWith(EmbeddedDefsRoot, StringComparison.OrdinalIgnoreCase))
            return p[EmbeddedDefsRoot.Length..];
        return p;
    }

    public static string ToEmbeddedPath(string defsRelativePath)
    {
        string rel = NormalizeDefsRelativePath(defsRelativePath);
        return EmbeddedDefsRoot + rel;
    }

    public static string ToOverrideAbsolutePath(Mod mod, string defsRelativePath)
    {
        string rel = NormalizeDefsRelativePath(defsRelativePath)
            .Replace('/', Path.DirectorySeparatorChar);
        return Path.Combine(Main.SavePath, "Mods", mod.Name, OverrideDefsRootDirName, rel);
    }
}

