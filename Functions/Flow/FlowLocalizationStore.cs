#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using Terraria;
using Terraria.Localization;
using Terraria.ModLoader;

namespace Luxcinder.Functions.Flow;

public static class FlowLocalizationStore
{
    private sealed class CacheEntry
    {
        public required Dictionary<string, string> Entries { get; init; }
        public DateTime? OverrideLastWriteUtc { get; init; }
    }

    private static readonly Dictionary<string, CacheEntry> Cache = new(StringComparer.OrdinalIgnoreCase);

    public static bool TryGetText(Mod mod, string key, out string value)        
    {
        value = string.Empty;
        if (mod == null || string.IsNullOrWhiteSpace(key))
            return false;

        string cultureName = Language.ActiveCulture.Name;
        if (TryGetTextForLocale(mod, cultureName, key, out value))
            return true;

        // Script content uses zh-Hans as the baseline; localization should be conservative.
        // Only apply fallback locales for cultures other than zh-Hans/en-US.
        if (cultureName.Equals("zh-Hans", StringComparison.OrdinalIgnoreCase) ||
            cultureName.Equals("en-US", StringComparison.OrdinalIgnoreCase))
            return false;

        if (TryGetTextForLocale(mod, "zh-Hans", key, out value))
            return true;

        if (TryGetTextForLocale(mod, "en-US", key, out value))
            return true;

        return false;
    }

    private static bool TryGetTextForLocale(Mod mod, string locale, string key, out string value)
    {
        value = string.Empty;
        if (!TryLoadLocale(mod, locale, out Dictionary<string, string>? entries) || entries == null)
            return false;

        if (!entries.TryGetValue(key, out string? v) || v == null)
            return false;

        value = v;
        return true;
    }

    private static bool TryLoadLocale(Mod mod, string locale, out Dictionary<string, string>? entries)
    {
        entries = null;

        string rel = $"Localization/{locale}.json";
        string overridePath = FlowPaths.ToOverrideAbsolutePath(mod, rel);
        DateTime? overrideLastWriteUtc = null;
        if (File.Exists(overridePath))
        {
            try
            {
                overrideLastWriteUtc = File.GetLastWriteTimeUtc(overridePath);
            }
            catch
            {
                overrideLastWriteUtc = null;
            }
        }

        string cacheKey = $"{mod.Name}|{locale}";
        if (Cache.TryGetValue(cacheKey, out CacheEntry? cached) &&
            cached.OverrideLastWriteUtc == overrideLastWriteUtc)
        {
            entries = cached.Entries;
            return true;
        }

        string? jsonText = null;
        try
        {
            if (overrideLastWriteUtc != null)
                jsonText = File.ReadAllText(overridePath, Encoding.UTF8);
        }
        catch
        {
            jsonText = null;
        }

        if (jsonText == null)
        {
            try
            {
                string embeddedPath = FlowPaths.ToEmbeddedPath(rel);
                byte[] bytes = mod.GetFileBytes(embeddedPath);
                jsonText = Encoding.UTF8.GetString(bytes);
            }
            catch
            {
                return false;
            }
        }

        try
        {
            var doc = JsonDocument.Parse(jsonText);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
                return false;

            if (!doc.RootElement.TryGetProperty("entries", out JsonElement entriesEl) ||
                entriesEl.ValueKind != JsonValueKind.Object)
                return false;

            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (JsonProperty prop in entriesEl.EnumerateObject())
            {
                if (prop.Value.ValueKind != JsonValueKind.String)
                    continue;
                map[prop.Name] = prop.Value.GetString() ?? string.Empty;
            }

            entries = map;
            Cache[cacheKey] = new CacheEntry
            {
                Entries = map,
                OverrideLastWriteUtc = overrideLastWriteUtc,
            };
            return true;
        }
        catch
        {
            return false;
        }
    }
}
