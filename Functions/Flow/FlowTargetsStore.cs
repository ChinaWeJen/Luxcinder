#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using Terraria.ModLoader;

namespace Luxcinder.Functions.Flow;

public static class FlowTargetsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    private sealed record Cached(FlowTargetsFile File, DateTime? OverrideModifiedUtc);

    private static readonly Dictionary<string, Cached> Cache = new(StringComparer.OrdinalIgnoreCase);

    public static bool TryGet(Mod mod, out FlowTargetsFile? file, out string? error)
    {
        file = null;
        error = null;
        if (mod == null)
        {
            error = "mod is null.";
            return false;
        }

        const string cacheKey = "api:flow_targets";
        const string relPath = "Api/flow_targets.json";
        return TryGetByPath(mod, cacheKey, relPath, out file, out error);
    }

    private static bool TryGetByPath(Mod mod, string cacheKey, string flowRelativePath, out FlowTargetsFile? file, out string? error)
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
                FlowTargetsFile? decoded = JsonSerializer.Deserialize<FlowTargetsFile>(text, JsonOptions);
                if (decoded == null)
                {
                    error = $"Flow targets decode failed: {overridePath}";
                    return false;
                }

                if (!TryValidate(decoded, out error))
                    return false;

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
            FlowTargetsFile? decoded = JsonSerializer.Deserialize<FlowTargetsFile>(text, JsonOptions);
            if (decoded == null)
            {
                error = $"Flow targets decode failed: {embeddedPath}";
                return false;
            }

            if (!TryValidate(decoded, out error))
                return false;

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

    private static bool TryValidate(FlowTargetsFile file, out string? error)
    {
        error = null;
        if (file.Version != 1)
        {
            error = $"Unsupported targets version: {file.Version}";
            return false;
        }

        if (file.Npcs == null)
            return true;

        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (FlowNpcTarget t in file.Npcs)
        {
            if (t == null)
                continue;
            string id = (t.Id ?? string.Empty).Trim();
            if (id.Length == 0)
            {
                error = "Flow targets contains empty npc id.";
                return false;
            }
            if (!ids.Add(id))
            {
                error = $"Flow targets contains duplicate npc id: {id}";
                return false;
            }
        }

        return true;
    }
}

