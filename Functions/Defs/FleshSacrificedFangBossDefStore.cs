#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using Terraria.ModLoader;

namespace Luxcinder.Functions.Defs;

public static class FleshSacrificedFangBossDefStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    private sealed record Cached(FleshSacrificedFangBossDefFile File, DateTime? OverrideModifiedUtc);

    private static Cached? _cache;

    public static bool TryGet(Mod mod, out FleshSacrificedFangBossDefFile? def, out string? error)
    {
        def = null;
        error = null;
        if (mod == null)
        {
            error = "mod is null.";
            return false;
        }

        const string relNew = "NPCs/Bosses/FleshSacrificedFang/FleshSacrificedFang.json";
        const string relLegacy = "Bosses/FleshSacrificedFang.json";
        string rel = ResolveRel(mod, relNew, relLegacy);

        string overridePath = DefsPaths.ToOverrideAbsolutePath(mod, rel);
        try
        {
            if (File.Exists(overridePath))
            {
                DateTime mtimeUtc = File.GetLastWriteTimeUtc(overridePath);
                if (_cache != null && _cache.OverrideModifiedUtc == mtimeUtc)
                {
                    def = _cache.File;
                    return true;
                }

                string text = File.ReadAllText(overridePath, Encoding.UTF8);
                FleshSacrificedFangBossDefFile? decoded =
                    JsonSerializer.Deserialize<FleshSacrificedFangBossDefFile>(text, JsonOptions);
                if (decoded == null)
                {
                    error = $"BossDef decode failed: {overridePath}";
                    return false;
                }

                if (!TryValidate(decoded, rel, out error))
                    return false;

                _cache = new Cached(decoded, mtimeUtc);
                def = decoded;
                return true;
            }
        }
        catch (Exception ex)
        {
            error = $"{ex.GetType().Name}: {ex.Message}";
            return false;
        }

        if (_cache != null && _cache.OverrideModifiedUtc == null)
        {
            def = _cache.File;
            return true;
        }

        try
        {
            string embeddedPath = DefsPaths.ToEmbeddedPath(rel);
            byte[] bytes = mod.GetFileBytes(embeddedPath);
            string text = Encoding.UTF8.GetString(bytes);
            FleshSacrificedFangBossDefFile? decoded =
                JsonSerializer.Deserialize<FleshSacrificedFangBossDefFile>(text, JsonOptions);
            if (decoded == null)
            {
                error = $"BossDef decode failed: {embeddedPath}";
                return false;
            }

            if (!TryValidate(decoded, rel, out error))
                return false;

            _cache = new Cached(decoded, null);
            def = decoded;
            return true;
        }
        catch (Exception ex)
        {
            error = $"{ex.GetType().Name}: {ex.Message}";
            return false;
        }
    }

    private static string ResolveRel(Mod mod, string relNew, string relLegacy)
    {
        if (File.Exists(DefsPaths.ToOverrideAbsolutePath(mod, relNew)))
            return relNew;
        if (File.Exists(DefsPaths.ToOverrideAbsolutePath(mod, relLegacy)))
            return relLegacy;

        if (mod.FileExists(DefsPaths.ToEmbeddedPath(relNew)))
            return relNew;
        if (mod.FileExists(DefsPaths.ToEmbeddedPath(relLegacy)))
            return relLegacy;

        return relNew;
    }

    private static bool TryValidate(FleshSacrificedFangBossDefFile def, string defsRelativePath, out string? error)
    {
        error = null;
        if (def.Version != 1)
        {
            error = $"Unsupported BossDef version: {def.Version}";
            return false;
        }

        if (!string.Equals(def.Id?.Trim(), "FleshSacrificedFang", StringComparison.OrdinalIgnoreCase))
        {
            error = $"BossDef id must be FleshSacrificedFang, got: {def.Id}";
            return false;
        }

        def.Phase2HpPct = Math.Clamp(def.Phase2HpPct, 0f, 1f);
        def.EnragedHpPct = Math.Clamp(def.EnragedHpPct, 0f, 1f);
        def.SprayDefaultIntervalTicks = Math.Max(1, def.SprayDefaultIntervalTicks);

        def.ChaseSpeedFactors ??= new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        if (!def.ChaseSpeedFactors.ContainsKey("normal"))
            def.ChaseSpeedFactors["normal"] = 1f;

        def.Skills ??= new Dictionary<string, FleshSacrificedFangSkillDef>(StringComparer.OrdinalIgnoreCase);
        foreach ((string k, FleshSacrificedFangSkillDef v) in def.Skills)
        {
            if (string.IsNullOrWhiteSpace(k))
            {
                error = $"BossDef skills has empty key: {defsRelativePath}";
                return false;
            }
            if (v == null || string.IsNullOrWhiteSpace(v.Type))
            {
                error = $"BossDef skill '{k}' missing type: {defsRelativePath}";
                return false;
            }
        }

        return true;
    }
}
