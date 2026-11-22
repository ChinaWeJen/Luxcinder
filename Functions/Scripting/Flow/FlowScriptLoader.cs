#nullable enable
using System;
using System.IO;
using System.Text;
using Terraria.ModLoader;

namespace Luxcinder.Functions.Scripting.Flow;

public static class FlowScriptLoader
{
    public static bool TryLoad(Mod mod, string flowRelativePath, out string? text, out string? error)
    {
        text = null;
        error = null;
        if (mod == null || string.IsNullOrWhiteSpace(flowRelativePath))
        {
            error = "Invalid args.";
            return false;
        }

        string rel = FlowScriptPaths.NormalizeFlowRelativePath(flowRelativePath);
        string overridePath = FlowScriptPaths.ToOverrideAbsolutePath(mod, rel);
#if !LUXCINDER_PRODUCTION
            overridePath = global::Luxcinder.DevelopmentBridge.DevEndpoint.LiveSourcePath(FlowScriptPaths.ToEmbeddedPath(rel)) ?? overridePath;
#endif

        try
        {
            if (File.Exists(overridePath))
            {
                text = File.ReadAllText(overridePath, Encoding.UTF8);
                return true;
            }
        }
        catch (Exception ex)
        {
            error = $"{ex.GetType().Name}: {ex.Message}";
            return false;
        }

        try
        {
            string embeddedPath = FlowScriptPaths.ToEmbeddedPath(rel);
            byte[] bytes = mod.GetFileBytes(embeddedPath);
            text = Encoding.UTF8.GetString(bytes);
            return true;
        }
        catch (Exception ex)
        {
            error = $"{ex.GetType().Name}: {ex.Message}";
            return false;
        }
    }

    public static string ToSourceName(string flowRelativePath)
    {
        string rel = FlowScriptPaths.NormalizeFlowRelativePath(flowRelativePath);
        return FlowScriptPaths.ToEmbeddedPath(rel);
    }
}

