#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using Terraria.ModLoader;

namespace Luxcinder.Functions.Flow;

public static class FlowProfileStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    private sealed record Cached(FlowProfileFile File, DateTime? OverrideModifiedUtc);

    private static readonly Dictionary<string, Cached> Cache = new(StringComparer.OrdinalIgnoreCase);

    public static bool TryGet(Mod mod, string profileId, out FlowProfileFile? profile, out string? error)
    {
        profile = null;
        error = null;
        if (mod == null || string.IsNullOrWhiteSpace(profileId))
        {
            error = "profileId is empty.";
            return false;
        }

        string id = profileId.Trim();
        string key = $"profile:{id}";
        string path = $"Profiles/{id}.json";
        return TryGetByPath(mod, key, path, out profile, out error);
    }

    private static bool TryGetByPath(Mod mod, string cacheKey, string flowRelativePath, out FlowProfileFile? profile, out string? error)
    {
        profile = null;
        error = null;

        string overridePath = FlowPaths.ToOverrideAbsolutePath(mod, flowRelativePath);
        try
        {
            if (File.Exists(overridePath))
            {
                DateTime mtimeUtc = File.GetLastWriteTimeUtc(overridePath);
                if (Cache.TryGetValue(cacheKey, out Cached? cached) && cached.OverrideModifiedUtc == mtimeUtc)
                {
                    profile = cached.File;
                    return true;
                }

                string text = File.ReadAllText(overridePath, Encoding.UTF8);
                FlowProfileFile? decoded = JsonSerializer.Deserialize<FlowProfileFile>(text, JsonOptions);
                if (decoded == null)
                {
                    error = $"Flow profile decode failed: {overridePath}";
                    return false;
                }

                if (!TryValidate(decoded, flowRelativePath, out error))
                    return false;

                Cache[cacheKey] = new Cached(decoded, mtimeUtc);
                profile = decoded;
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
            profile = embeddedCached.File;
            return true;
        }

        try
        {
            string embeddedPath = FlowPaths.ToEmbeddedPath(flowRelativePath);
            byte[] bytes = mod.GetFileBytes(embeddedPath);
            string text = Encoding.UTF8.GetString(bytes);
            FlowProfileFile? decoded = JsonSerializer.Deserialize<FlowProfileFile>(text, JsonOptions);
            if (decoded == null)
            {
                error = $"Flow profile decode failed: {embeddedPath}";
                return false;
            }

            if (!TryValidate(decoded, flowRelativePath, out error))
                return false;

            Cache[cacheKey] = new Cached(decoded, null);
            profile = decoded;
            return true;
        }
        catch (Exception ex)
        {
            error = $"{ex.GetType().Name}: {ex.Message}";
            return false;
        }
    }

    private static bool TryValidate(FlowProfileFile profile, string flowRelativePath, out string? error)
    {
        error = null;
        if (profile.Version != 1)
        {
            error = $"Unsupported profile version: {profile.Version}";
            return false;
        }

        if (string.IsNullOrWhiteSpace(profile.Id))
        {
            error = "Profile id is empty.";
            return false;
        }

        // Profiles/<id>.json should match id (best-effort).
        string fileName = Path.GetFileNameWithoutExtension(flowRelativePath.Replace('\\', '/'));
        if (!string.IsNullOrWhiteSpace(fileName) &&
            !string.Equals(fileName, profile.Id, StringComparison.OrdinalIgnoreCase))
        {
            error = $"Profile id mismatch: file={fileName} json.id={profile.Id}";
            return false;
        }

        if (profile.Presenter != null && string.IsNullOrWhiteSpace(profile.Presenter.Type))
        {
            error = "Presenter.type is empty.";
            return false;
        }

        return true;
    }
}
