using System;
using System.Collections.Generic;
using System.IO;
using Terraria.ModLoader;

namespace Luxcinder.Functions.NPCChat2.Parser;

/// <summary>
/// 脚本加载器（带缓存）
/// </summary>
public class ScriptLoader
{
    private static readonly Dictionary<string, Core.DialogueScript> _cache = new();

    /// <summary>
    /// 加载脚本（从 Mod 资源）
    /// </summary>
    /// <param name="path">Mod 相对路径，如 "Content/NPCs/Siay/dialogue"</param>
    public static Core.DialogueScript Load(string path)
    {
        if (_cache.TryGetValue(path, out var cached))
            return cached;

        var mod = ModContent.GetInstance<Luxcinder>();
        string fullPath = path.EndsWith(".luxscript2") ? path : path + ".luxscript2";

        if (!mod.FileExists(fullPath))
        {
            throw new FileNotFoundException($"Script not found: {fullPath}");
        }

        byte[] bytes = mod.GetFileBytes(fullPath);
        string source = System.Text.Encoding.UTF8.GetString(bytes);

        var script = LuxScript2Parser.Parse(source, fullPath);
        _cache[path] = script;

        return script;
    }

    /// <summary>
    /// 从字符串解析脚本（不缓存）
    /// </summary>
    public static Core.DialogueScript ParseFromString(string source, string sourcePath = null)
    {
        return LuxScript2Parser.Parse(source, sourcePath);
    }

    /// <summary>
    /// 清除缓存
    /// </summary>
    public static void ClearCache()
    {
        _cache.Clear();
    }

    /// <summary>
    /// 预加载脚本
    /// </summary>
    public static void Preload(params string[] paths)
    {
        foreach (var path in paths)
        {
            try
            {
                Load(path);
            }
            catch (Exception ex)
            {
                ModContent.GetInstance<Luxcinder>()?.Logger?.Warn($"Failed to preload script {path}: {ex.Message}");
            }
        }
    }
}
