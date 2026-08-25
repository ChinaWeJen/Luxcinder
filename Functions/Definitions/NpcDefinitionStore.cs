#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using Luxcinder.Common;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Functions.Defs;

public static class NpcDefStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    private sealed record Cached(NpcDefFile File, DateTime? OverrideModifiedUtc);

    private static readonly Dictionary<string, Cached> Cache = new(StringComparer.OrdinalIgnoreCase);

    public static bool TryGetTownNpcDef(Mod mod, NPC? hostNpc, string npcId, out NpcDefFile? def, out string? error)
    {
        def = null;
        error = null;

        if (mod == null || string.IsNullOrWhiteSpace(npcId))
        {
            error = "npcId is empty.";
            return false;
        }

        string id = npcId.Trim();

        var relCandidates = new List<string>();
        Type? npcType = hostNpc?.ModNPC?.GetType();
        if (npcType != null &&
            ContentPathConventions.TryGetContentRelativePath(npcType, $"{id}.json", out string? fromType, out _))
        {
            relCandidates.Add(fromType!);
        }

        relCandidates.Add($"NPCs/{id}/{id}.json");
        relCandidates.Add($"NPCs/TownNPCs/{id}.json"); // legacy

        foreach (string rel in relCandidates)
        {
            string overridePath = DefsPaths.ToOverrideAbsolutePath(mod, rel);
            string embeddedPath = DefsPaths.ToEmbeddedPath(rel);

            if (!File.Exists(overridePath) && !mod.FileExists(embeddedPath))
                continue;

            string cacheKey = $"townnpc:{id}:{rel}";
            return TryGetByPath(mod, cacheKey, rel, out def, out error);
        }

        error = $"NpcDef not found: {id}";
        return false;
    }

    private static bool TryGetByPath(
        Mod mod,
        string cacheKey,
        string defsRelativePath,
        out NpcDefFile? def,
        out string? error
    )
    {
        def = null;
        error = null;

        string overridePath = DefsPaths.ToOverrideAbsolutePath(mod, defsRelativePath);
        try
        {
            if (File.Exists(overridePath))
            {
                DateTime mtimeUtc = File.GetLastWriteTimeUtc(overridePath);
                if (Cache.TryGetValue(cacheKey, out Cached? cached) && cached.OverrideModifiedUtc == mtimeUtc)
                {
                    def = cached.File;
                    return true;
                }

                string text = File.ReadAllText(overridePath, Encoding.UTF8);
                NpcDefFile? decoded = JsonSerializer.Deserialize<NpcDefFile>(text, JsonOptions);
                if (decoded == null)
                {
                    error = $"NpcDef decode failed: {overridePath}";
                    return false;
                }

                if (!TryValidate(decoded, defsRelativePath, out error))
                    return false;

                Cache[cacheKey] = new Cached(decoded, mtimeUtc);
                def = decoded;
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
            def = embeddedCached.File;
            return true;
        }

        try
        {
            string embeddedPath = DefsPaths.ToEmbeddedPath(defsRelativePath);
            byte[] bytes = mod.GetFileBytes(embeddedPath);
            string text = Encoding.UTF8.GetString(bytes);
            NpcDefFile? decoded = JsonSerializer.Deserialize<NpcDefFile>(text, JsonOptions);
            if (decoded == null)
            {
                error = $"NpcDef decode failed: {embeddedPath}";
                return false;
            }

            if (!TryValidate(decoded, defsRelativePath, out error))
                return false;

            Cache[cacheKey] = new Cached(decoded, null);
            def = decoded;
            return true;
        }
        catch (Exception ex)
        {
            error = $"{ex.GetType().Name}: {ex.Message}";
            return false;
        }
    }

    private static bool TryValidate(NpcDefFile def, string defsRelativePath, out string? error)
    {
        error = null;
        if (def.Version != 1)
        {
            error = $"Unsupported NpcDef version: {def.Version}";
            return false;
        }

        if (string.IsNullOrWhiteSpace(def.Id))
        {
            error = "NpcDef id is empty.";
            return false;
        }

        string fileName = Path.GetFileNameWithoutExtension(defsRelativePath.Replace('\\', '/'));
        if (!string.IsNullOrWhiteSpace(fileName) &&
            !string.Equals(fileName, def.Id, StringComparison.OrdinalIgnoreCase))
        {
            error = $"NpcDef id mismatch: file={fileName} json.id={def.Id}";
            return false;
        }

        return true;
    }
}

