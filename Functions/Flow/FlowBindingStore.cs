#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using Terraria.ModLoader;

namespace Luxcinder.Functions.Flow;

public static class FlowBindingStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    private sealed record Cached(FlowBindingFile File, DateTime? OverrideModifiedUtc);

    private static readonly Dictionary<string, Cached> Cache = new(StringComparer.OrdinalIgnoreCase);

    public static bool TryGetNpcBindings(Mod mod, string npcId, out FlowBindingFile? file, out string? error)
    {
        string key = $"npc:{npcId}";
        string path = $"Bindings/NPC/{npcId}.json";
        return TryGetByPath(mod, key, path, out file, out error);
    }

    private static bool TryGetByPath(Mod mod, string cacheKey, string flowRelativePath, out FlowBindingFile? file, out string? error)
    {
        file = null;
        error = null;

        string overridePath = FlowPaths.ToOverrideAbsolutePath(mod, flowRelativePath);
        try
        {
            if (File.Exists(overridePath))
            {
                DateTime mtimeUtc = File.GetLastWriteTimeUtc(overridePath);
                if (Cache.TryGetValue(cacheKey, out Cached? cached) && cached.OverrideModifiedUtc == mtimeUtc)
                {
                    file = cached.File;
                    return true;
                }

                string text = File.ReadAllText(overridePath, Encoding.UTF8);
                FlowBindingFile? decoded = JsonSerializer.Deserialize<FlowBindingFile>(text, JsonOptions);
                if (decoded == null)
                {
                    error = $"Flow binding decode failed: {overridePath}";
                    return false;
                }

                Cache[cacheKey] = new Cached(decoded, mtimeUtc);
                file = decoded;
                return true;
            }
        }
        catch (Exception ex)
        {
            error = $"{ex.GetType().Name}: {ex.Message}";
            return false;
        }

        if (Cache.TryGetValue(cacheKey, out Cached? embeddedCached) && embeddedCached.OverrideModifiedUtc == null)
        {
            file = embeddedCached.File;
            return true;
        }

        try
        {
            string embeddedPath = FlowPaths.ToEmbeddedPath(flowRelativePath);
            byte[] bytes = mod.GetFileBytes(embeddedPath);
            string text = Encoding.UTF8.GetString(bytes);
            FlowBindingFile? decoded = JsonSerializer.Deserialize<FlowBindingFile>(text, JsonOptions);
            if (decoded == null)
            {
                error = $"Flow binding decode failed: {embeddedPath}";
                return false;
            }

            Cache[cacheKey] = new Cached(decoded, null);
            file = decoded;
            return true;
        }
        catch (Exception ex)
        {
            error = $"{ex.GetType().Name}: {ex.Message}";
            return false;
        }
    }
}

