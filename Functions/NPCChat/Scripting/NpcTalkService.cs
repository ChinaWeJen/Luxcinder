#nullable enable
using System;
using System.IO;
using System.Text;
using Luxcinder.Functions.Defs;
using Luxcinder.Functions.LuxScriptV2;
using Luxcinder.Functions.NPCChat;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Functions.NPCChat.Scripting;

public static class NpcTalkService
{
    public static bool TryStartNpcTalk(Mod mod, NPC npc, string npcId)
    {
        if (mod == null || npc == null || string.IsNullOrWhiteSpace(npcId))
            return false;

        if (Main.netMode == NetmodeID.Server)
            return false;

        if (!TryResolveTownNpcScript(mod, npcId, out NpcDefFile? def, out string? scriptDefsRelativePath, out string? error))
        {
            if (!string.IsNullOrWhiteSpace(error))
                mod.Logger.Warn($"[NpcTalk] Def/script resolve failed (npc:{npcId}): {error}");
            return false;
        }

        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            NpcTalkNet.ClientStart(mod, npc, npcId, def!);
            return true;
        }

        return TryStartLocal(mod, npc, npcId, def!, scriptDefsRelativePath!, out _);
    }

    internal static bool TryResolveTownNpcScript(
        Mod mod,
        string npcId,
        out NpcDefFile? def,
        out string? scriptDefsRelativePath,
        out string? error
    )
    {
        def = null;
        scriptDefsRelativePath = null;
        error = null;

        if (!NpcDefStore.TryGetTownNpcDef(mod, npcId, out def, out error) || def == null)
            return false;

        string defsRel = $"NPCs/TownNPCs/{npcId}.json";
        string dir = Path.GetDirectoryName(defsRel.Replace('\\', '/'))?.Replace('\\', '/') ?? "NPCs/TownNPCs";

        string scriptRel = string.IsNullOrWhiteSpace(def.Script) ? $"{npcId}.luxscript" : def.Script!.Trim();
        scriptRel = scriptRel.Replace('\\', '/').TrimStart('/');

        if (!scriptRel.Contains('/'))
            scriptDefsRelativePath = $"{dir}/{scriptRel}";
        else
            scriptDefsRelativePath = scriptRel.StartsWith("NPCs/", StringComparison.OrdinalIgnoreCase) ||
                                    scriptRel.StartsWith("Defs/", StringComparison.OrdinalIgnoreCase) ||
                                    scriptRel.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase)
                ? DefsPaths.NormalizeDefsRelativePath(scriptRel)
                : $"{dir}/{scriptRel}";

        return true;
    }

    internal static bool TryLoadScriptText(Mod mod, string scriptDefsRelativePath, out string? text, out string? error)
    {
        text = null;
        error = null;

        if (mod == null || string.IsNullOrWhiteSpace(scriptDefsRelativePath))
        {
            error = "script path is empty.";
            return false;
        }

        string rel = DefsPaths.NormalizeDefsRelativePath(scriptDefsRelativePath);
        string overridePath = DefsPaths.ToOverrideAbsolutePath(mod, rel);

        try
        {
            if (File.Exists(overridePath))
            {
                text = File.ReadAllText(overridePath, Encoding.UTF8);
                return true;
            }
        }
        catch (Exception ex)
        {
            error = $"{ex.GetType().Name}: {ex.Message}";
            return false;
        }

        try
        {
            string embeddedPath = DefsPaths.ToEmbeddedPath(rel);
            byte[] bytes = mod.GetFileBytes(embeddedPath);
            text = Encoding.UTF8.GetString(bytes);
            return true;
        }
        catch (Exception ex)
        {
            error = $"file not found ({ex.GetType().Name})";
            return false;
        }
    }

    internal static bool TryStartLocal(Mod mod, NPC npc, string npcId, NpcDefFile def, string scriptDefsRelativePath, out string? error)
    {
        error = null;

        if (!TryLoadScriptText(mod, scriptDefsRelativePath, out string? scriptText, out string? loadError) || scriptText == null)
        {
            error = loadError;
            var line = new DialogueLine(() => $"[NpcTalk] 脚本加载失败：{npcId}", def.DefaultPortrait)
                .OnEnd(NPCChatAPI.Close);
            NPCChatAPI.Start(npc, line);
            return true;
        }

        LuxScriptV2Script script;
        try
        {
            script = LuxScriptV2Parser.Parse(scriptDefsRelativePath, scriptText);
        }
        catch (Exception ex)
        {
            error = $"{ex.GetType().Name}: {ex.Message}";
            var line = new DialogueLine(() => $"[NpcTalk] 脚本解析失败：{ex.Message}", def.DefaultPortrait)
                .OnEnd(NPCChatAPI.Close);
            NPCChatAPI.Start(npc, line);
            return true;
        }

        if (!LuxScriptV2Validator.TryValidate(script, out string? validateError, out var warnings))
        {
            error = validateError;
            var line = new DialogueLine(() => $"[NpcTalk] 脚本校验失败：{validateError}", def.DefaultPortrait)
                .OnEnd(NPCChatAPI.Close);
            NPCChatAPI.Start(npc, line);
            return true;
        }

        if (warnings.Count > 0)
        {
            mod.Logger.Warn($"[NpcTalk] Lint warnings: {scriptDefsRelativePath} ({warnings.Count})");
            foreach (string w in warnings.Take(5))
                mod.Logger.Warn($"[NpcTalk] {w}");
        }

        var ctx = new LuxScriptV2RuntimeContext(mod, npc, Main.LocalPlayer, def.DefaultPortrait);
        var runner = new LuxScriptV2Runner(script, ctx, new LuxScriptV2ActionInvoker());
        runner.Start("npcTalk");

        bool closedByRunner = false;
        void OnDialogueEnd()
        {
            if (closedByRunner || runner.IsEnded)
                return;
            runner.Cancel();
            NPCChatAPI.OnDialogueEnd -= OnDialogueEnd;
        }

        NPCChatAPI.OnDialogueEnd += OnDialogueEnd;

        var driver = new DialogueLine(
            () => runner.CurrentYield.Kind == LuxScriptV2YieldKind.Text ? runner.CurrentYield.Text : string.Empty,
            () => def.DefaultPortrait
        );

        driver
            .WithOptions(() =>
            {
                if (runner.CurrentYield.Kind != LuxScriptV2YieldKind.Choice)
                    return Array.Empty<Func<string>>();
                return runner.CurrentYield.Options.Select(o => (Func<string>)(() => o)).ToArray();
            })
            .OnSelect(runner.SelectOption)
            .OnEnter(() =>
            {
                if (def.AlsoToTerraChat && runner.CurrentYield.Kind == LuxScriptV2YieldKind.Text)
                    Main.NewText(runner.CurrentYield.Text);
            })
            .OnEnd(() =>
            {
                runner.Advance();
                if (runner.EndStatus == LuxScriptV2EndStatus.Faulted)
                {
                    mod.Logger.Warn($"[NpcTalk] Runtime error: {scriptDefsRelativePath} ({runner.LastError})");
                    Main.NewText($"[NpcTalk] 脚本运行失败：{runner.LastError}");
                    closedByRunner = true;
                    NPCChatAPI.OnDialogueEnd -= OnDialogueEnd;
                    NPCChatAPI.Close();
                    return;
                }

                if (runner.IsEnded)
                {
                    closedByRunner = true;
                    NPCChatAPI.OnDialogueEnd -= OnDialogueEnd;
                    NPCChatAPI.Close();
                }
            });

        driver.Then(driver);
        NPCChatAPI.Start(npc, driver);
        return true;
    }
}
