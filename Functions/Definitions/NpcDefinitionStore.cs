#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using Luxcinder.Common;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Functions.Definitions;

public static class NpcDefinitionStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    private sealed record Cached(NpcDefinition File, DateTime? OverrideModifiedUtc);

    private static readonly Dictionary<string, Cached> Cache = new(StringComparer.OrdinalIgnoreCase);

    public static bool TryGetTownNpcDefinition(Mod mod, NPC? hostNpc, string npcId, out NpcDefinition? definition, out string? error)
    {
        definition = null;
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
            string overridePath = DefinitionPaths.ToOverrideAbsolutePath(mod, rel);
#if !LUXCINDER_PRODUCTION
            overridePath = global::Luxcinder.DevelopmentBridge.DevEndpoint.LiveSourcePath(DefinitionPaths.ToEmbeddedPath(rel)) ?? overridePath;
#endif
            string embeddedPath = DefinitionPaths.ToEmbeddedPath(rel);

            if (!File.Exists(overridePath) && !mod.FileExists(embeddedPath))
                continue;

            string cacheKey = $"townnpc:{id}:{rel}";
            return TryGetByPath(mod, cacheKey, rel, out definition, out error);
        }

        error = $"NpcDef not found: {id}";
        return false;
    }

    private static bool TryGetByPath(
        Mod mod,
        string cacheKey,
        string defsRelativePath,
        out NpcDefinition? definition,
        out string? error
    )
    {
        definition = null;
        error = null;

        string overridePath = DefinitionPaths.ToOverrideAbsolutePath(mod, defsRelativePath);
#if !LUXCINDER_PRODUCTION
            overridePath = global::Luxcinder.DevelopmentBridge.DevEndpoint.LiveSourcePath(DefinitionPaths.ToEmbeddedPath(defsRelativePath)) ?? overridePath;
#endif
        try
        {
            if (File.Exists(overridePath))
            {
                DateTime mtimeUtc = File.GetLastWriteTimeUtc(overridePath);
                if (Cache.TryGetValue(cacheKey, out Cached? cached) && cached.OverrideModifiedUtc == mtimeUtc)
                {
                    definition = cached.File;
                    return true;
                }

                string text = File.ReadAllText(overridePath, Encoding.UTF8);
                NpcDefinition? decoded = JsonSerializer.Deserialize<NpcDefinition>(text, JsonOptions);
                if (decoded == null)
                {
                    error = $"NpcDef decode failed: {overridePath}";
                    return false;
                }

                if (!TryValidate(decoded, defsRelativePath, out error))
                    return false;

                Cache[cacheKey] = new Cached(decoded, mtimeUtc);
                definition = decoded;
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
            definition = embeddedCached.File;
            return true;
        }

        try
        {
            string embeddedPath = DefinitionPaths.ToEmbeddedPath(defsRelativePath);
            byte[] bytes = mod.GetFileBytes(embeddedPath);
            string text = Encoding.UTF8.GetString(bytes);
            NpcDefinition? decoded = JsonSerializer.Deserialize<NpcDefinition>(text, JsonOptions);
            if (decoded == null)
            {
                error = $"NpcDef decode failed: {embeddedPath}";
                return false;
            }

            if (!TryValidate(decoded, defsRelativePath, out error))
                return false;

            Cache[cacheKey] = new Cached(decoded, null);
            definition = decoded;
            return true;
        }
        catch (Exception ex)
        {
            error = $"{ex.GetType().Name}: {ex.Message}";
            return false;
        }
    }

    private static bool TryValidate(NpcDefinition definition, string defsRelativePath, out string? error)
    {
        error = null;
        if (definition.Version != 1)
        {
            error = $"Unsupported NpcDef version: {definition.Version}";
            return false;
        }

        if (string.IsNullOrWhiteSpace(definition.Id))
        {
            error = "NpcDef id is empty.";
            return false;
        }

        string fileName = Path.GetFileNameWithoutExtension(defsRelativePath.Replace('\\', '/'));
        if (!string.IsNullOrWhiteSpace(fileName) &&
            !string.Equals(fileName, definition.Id, StringComparison.OrdinalIgnoreCase))
        {
            error = $"NpcDef id mismatch: file={fileName} json.id={definition.Id}";
            return false;
        }

        return true;
    }
}

