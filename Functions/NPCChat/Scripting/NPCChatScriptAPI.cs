#nullable enable
using System;
using System.IO;
using System.Linq;
using System.Text;
using Luxcinder.Functions.Flow;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Functions.NPCChat.Scripting;

public static class NPCChatScriptAPI
{
    public static void Start(NPC npc, Mod mod, string scriptPath, string entryLabel = "start", string? defaultAvatarPath = null)
    {
        string? scriptText = TryLoadScriptText(mod, scriptPath, out string? loadError);
        
        if (scriptText == null)
        {
            mod.Logger.Warn($"[NPCChatScript] Load failed: {scriptPath} ({loadError})");
            var line = new DialogueLine(() => $"[NPCChatScript] 脚本加载失败：{scriptPath}", defaultAvatarPath)
                .OnEnd(NPCChatAPI.Close);
            NPCChatAPI.Start(npc, line);
            return;
        }

        DialogueScript script;
        try
        {
            script = DialogueScriptParser.Parse(scriptPath, scriptText);
        }
        catch (Exception ex)
        {
            mod.Logger.Warn($"[NPCChatScript] Parse failed: {scriptPath} ({ex.GetType().Name}: {ex.Message})");
            var line = new DialogueLine(() => $"[NPCChatScript] 脚本解析失败：{ex.Message}", defaultAvatarPath)
                .OnEnd(NPCChatAPI.Close);
            NPCChatAPI.Start(npc, line);
            return;
        }

        var ctx = new DialogueScriptContext(mod, npc, Main.LocalPlayer, defaultAvatarPath);
        var runner = new DialogueRunner(script, ctx);
        runner.Start(entryLabel);

        var driver = new DialogueLine(
            () => runner.CurrentText,
            () => runner.CurrentAvatarPath ?? defaultAvatarPath
        );

        driver
            .WithOptions(() => runner.CurrentOptions.Select(o => (Func<string>)(() => o)).ToArray())
            .OnSelect(runner.SelectOption)
            .OnEnd(() =>
            {
                runner.Advance();
                if (runner.IsEnded)
                    NPCChatAPI.Close();
            });

        driver.Then(driver);
        NPCChatAPI.Start(npc, driver);
    }

    private static string? TryLoadScriptText(Mod mod, string scriptPath, out string? error)
    {
        error = null;

        string normalizedFlowRel = FlowPaths.NormalizeFlowRelativePath(scriptPath);
        string embeddedCandidate = FlowPaths.ToEmbeddedPath(normalizedFlowRel);
        string overrideCandidate = FlowPaths.ToOverrideAbsolutePath(mod, normalizedFlowRel);

        try
        {
            if (Path.IsPathRooted(scriptPath) && File.Exists(scriptPath))
                return File.ReadAllText(scriptPath, Encoding.UTF8);
        }
        catch (Exception ex)
        {
            error = $"{ex.GetType().Name}: {ex.Message}";
            return null;
        }

        try
        {
            // Preferred override root: .../Mods/<ModName>/flow/<path relative to Assets/Flow/>
            if (File.Exists(overrideCandidate))
                return File.ReadAllText(overrideCandidate, Encoding.UTF8);

            // Backward compat: old override root .../dialogue/ keeps working for existing workflows.
            string normalized = scriptPath.Replace('\\', '/');
            string legacyOverridePath = Path.Combine(
                Main.SavePath,
                "Mods",
                mod.Name,
                "dialogue",
                normalized.Replace('/', Path.DirectorySeparatorChar)
            );

            if (File.Exists(legacyOverridePath))
                return File.ReadAllText(legacyOverridePath, Encoding.UTF8);

            string legacyOverrideByName = Path.Combine(
                Main.SavePath,
                "Mods",
                mod.Name,
                "dialogue",
                Path.GetFileName(normalized)
            );

            if (File.Exists(legacyOverrideByName))
                return File.ReadAllText(legacyOverrideByName, Encoding.UTF8);
        }
        catch
        {
            // ignore and try embedded
        }

        try
        {
            // Allow both "Assets/Flow/<...>" and flow-relative "<...>" paths.
            string embeddedPath = scriptPath.Replace('\\', '/').TrimStart('/');
            bool isModRootPath =
                embeddedPath.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase) ||
                embeddedPath.StartsWith("Content/", StringComparison.OrdinalIgnoreCase);
            if (!isModRootPath)
                embeddedPath = embeddedCandidate;

            byte[] bytes = mod.GetFileBytes(embeddedPath);
            return Encoding.UTF8.GetString(bytes);
        }
        catch (Exception ex)
        {
            error = $"file not found ({ex.GetType().Name})";
            return null;
        }
    }
}
