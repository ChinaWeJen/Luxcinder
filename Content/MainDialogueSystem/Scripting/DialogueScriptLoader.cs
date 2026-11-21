using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Terraria.ModLoader;

namespace Luxcinder.Content.MainDialogueSystem.Scripting;

/// <summary>
/// 脚本加载器（带缓存）
/// </summary>
public class DialogueScriptLoader
{
    private static readonly Dictionary<string, Core.DialogueScript> _cache = new();
    private const int MaxLoggedParseErrors = 20;

    private static Core.DialogueScript ParseWithDiagnostics(string source, string sourcePath, Mod mod, bool strict = false)
    {
        var lexer = new DialogueScriptLexer(source);
        var tokens = lexer.Tokenize();
        var parser = new DialogueScriptParser(tokens);
        var script = parser.ParseScript();
        script.SourcePath = sourcePath;

        if (strict)
        {
            var errors = new List<string>(parser.Errors.Select(error => error.ToString()));
            if (script.ParagraphList.Count == 0) errors.Add("Script has no paragraphs.");
            if (!string.IsNullOrEmpty(script.BeginParagraph) && script.GetParagraph(script.BeginParagraph) == null)
                errors.Add("Unknown begin paragraph: " + script.BeginParagraph);
            foreach (var paragraph in script.ParagraphList)
            {
                foreach (var option in paragraph.Options)
                    if (!string.IsNullOrEmpty(option.TargetParagraph) && script.GetParagraph(option.TargetParagraph) == null)
                        errors.Add("Unknown option target: " + option.TargetParagraph);
                foreach (var action in paragraph.Actions)
                    if ((action.Type == Core.DialogueActionType.Jump || action.Type == Core.DialogueActionType.JumpWithReturn)
                        && !string.IsNullOrEmpty(action.Parameter) && script.GetParagraph(action.Parameter) == null)
                        errors.Add("Unknown jump target: " + action.Parameter);
            }
            if (errors.Count > 0) throw new InvalidDataException(string.Join("; ", errors.Take(MaxLoggedParseErrors)));
        }

        if (parser.Errors.Count > 0)
        {
            mod?.Logger?.Warn($"NPCChatScript(.luxscript2) 解析到 {parser.Errors.Count} 个问题：{sourcePath}");
            foreach (var err in parser.Errors.Take(MaxLoggedParseErrors))
                mod?.Logger?.Warn(err);

            if (parser.Errors.Count > MaxLoggedParseErrors)
                mod?.Logger?.Warn($"（其余 {parser.Errors.Count - MaxLoggedParseErrors} 条已省略）");
        }

        ValidateScriptLinks(script, mod);
        return script;
    }

    private static void ValidateScriptLinks(Core.DialogueScript script, Mod mod)
    {
        if (script == null || mod?.Logger == null)
            return;

        foreach (var paragraph in script.ParagraphList)
        {
            if (paragraph == null)
                continue;

            for (int i = 0; i < paragraph.Options.Count; i++)
            {
                var opt = paragraph.Options[i];
                if (opt == null)
                    continue;

                if (!string.IsNullOrEmpty(opt.TargetParagraph) && script.GetParagraph(opt.TargetParagraph) == null)
                {
                    mod.Logger.Warn(
                        $"NPCChatScript(.luxscript2) 无效 Option 目标：script={script.SourcePath}, paragraph={paragraph.Name ?? paragraph.Index.ToString()}, optionIndex={i}, target={opt.TargetParagraph}");
                }
            }

            foreach (var action in paragraph.Actions)
            {
                if (action == null)
                    continue;

                if ((action.Type == Core.DialogueActionType.Jump || action.Type == Core.DialogueActionType.JumpWithReturn) &&
                    !string.IsNullOrEmpty(action.Parameter) &&
                    script.GetParagraph(action.Parameter) == null)
                {
                    mod.Logger.Warn(
                        $"NPCChatScript(.luxscript2) 无效 Jump 目标：script={script.SourcePath}, paragraph={paragraph.Name ?? paragraph.Index.ToString()}, target={action.Parameter}");
                }
            }
        }
    }

    /// <summary>
    /// 加载脚本（从 Mod 资源）
    /// </summary>
    /// <param name="path">Mod 相对路径，如 "Content/NPCs/TownNPCs/Example/Dialogues/Intro"</param>
    public static Core.DialogueScript Load(string path)
    {
        path = NormalizePath(path);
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

        var script = ParseWithDiagnostics(source, fullPath, mod);
        _cache[path] = script;
#if !LUXCINDER_PRODUCTION
        if (global::Luxcinder.DevelopmentBridge.DevEndpoint.LiveSourcePath(fullPath) != null)
        {
            try { return ReloadDevelopment(path); }
            catch (Exception ex) { mod.Logger.Warn("Dialogue source rejected; keeping packaged script: " + ex.Message); }
        }
#endif
        return script;
    }

    private static string NormalizePath(string path)
    {
        path = path.Replace('\\', '/');
        return path.EndsWith(".luxscript2", StringComparison.OrdinalIgnoreCase) ? path[..^11] : path;
    }

#if !LUXCINDER_PRODUCTION
    internal static Core.DialogueScript ReloadDevelopment(string path, Mod owner = null)
    {
        path = NormalizePath(path);
        string embedded = path + ".luxscript2";
        var mod = owner ?? ModContent.GetInstance<Luxcinder>();
        string local = global::Luxcinder.DevelopmentBridge.DevEndpoint.LiveSourcePath(embedded);
        string source = local != null ? File.ReadAllText(local) : System.Text.Encoding.UTF8.GetString(mod.GetFileBytes(embedded));
        var candidate = ParseWithDiagnostics(source, embedded, mod, strict: true);
        _cache[path] = candidate;
        return candidate;
    }
#endif

    /// <summary>
    /// 从字符串解析脚本（不缓存）
    /// </summary>
    public static Core.DialogueScript ParseFromString(string source, string sourcePath = null)
    {
        var mod = ModContent.GetInstance<Luxcinder>();
        return ParseWithDiagnostics(source, sourcePath, mod);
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
