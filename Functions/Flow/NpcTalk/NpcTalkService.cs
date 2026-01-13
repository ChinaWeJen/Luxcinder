#nullable enable
using System;
using System.Linq;
using Luxcinder.Common;
using Luxcinder.Functions.Defs;
using Luxcinder.Functions.Flow;
using Luxcinder.Functions.LuxScript;
using Luxcinder.Functions.NPCChat;
using Luxcinder.Functions.NPCChat.Scripting;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Functions.Flow.NpcTalk;

public static class NpcTalkService
{
    public static bool TryStartNpcTalk(Mod mod, NPC npc, string npcId)
    {
        if (mod == null || npc == null || string.IsNullOrWhiteSpace(npcId))
            return false;

        if (Main.netMode == NetmodeID.Server)
            return false;

        if (!TryResolveTownNpcScript(mod, npc, npcId, out NpcDefFile? def, out string? scriptFlowRelativePath, out string? error))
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

        return TryStartLocal(mod, npc, npcId, def!, scriptFlowRelativePath!, out _);
    }

    internal static bool TryResolveTownNpcScript(
        Mod mod,
        NPC? hostNpc,
        string npcId,
        out NpcDefFile? def,
        out string? scriptFlowRelativePath,
        out string? error
    )
    {
        def = null;
        scriptFlowRelativePath = null;
        error = null;

        if (!NpcDefStore.TryGetTownNpcDef(mod, hostNpc, npcId, out def, out error) || def == null)
            return false;

        string scriptRel = (def.Script ?? string.Empty).Trim();
        Type? npcType = hostNpc?.ModNPC?.GetType();
        string defaultFlowRel = TryGetDefaultScriptPath(npcType, npcId);

        if (string.IsNullOrWhiteSpace(scriptRel))
        {
            scriptFlowRelativePath = defaultFlowRel;
            return true;
        }

        scriptRel = scriptRel.Replace('\\', '/').TrimStart('/');

        if (!scriptRel.Contains('/'))
        {
            int slash = defaultFlowRel.LastIndexOf('/');
            scriptFlowRelativePath = slash > 0 ? $"{defaultFlowRel[..slash]}/{scriptRel}" : scriptRel;
            return true;
        }

        if (scriptRel.StartsWith("Content/", StringComparison.OrdinalIgnoreCase) ||
            scriptRel.StartsWith(FlowPaths.LegacyEmbeddedFlowRoot, StringComparison.OrdinalIgnoreCase))
        {
            scriptFlowRelativePath = FlowPaths.NormalizeFlowRelativePath(scriptRel);
            return true;
        }

        scriptFlowRelativePath = scriptRel;
        return true;
    }

    private static string TryGetDefaultScriptPath(Type? npcType, string npcId)
    {
        if (npcType != null &&
            ContentPathConventions.TryGetContentRelativePath(npcType, $"{npcType.Name}.luxscript", out string? rel, out _))
        {
            return rel;
        }

        return $"NPCs/{npcId}/{npcId}.luxscript";
    }

    internal static bool TryStartLocal(
        Mod mod,
        NPC npc,
        string npcId,
        NpcDefFile def,
        string scriptFlowRelativePath,
        out string? error
    )
    {
        error = null;

        if (!FlowScriptLoader.TryLoad(mod, scriptFlowRelativePath, out string? scriptText, out string? loadError) || scriptText == null)
        {
            error = loadError;
            var line = new DialogueLine(() => $"[NpcTalk] 脚本加载失败：{npcId}", def.DefaultPortrait)
                .OnEnd(NPCChatAPI.Close);
            NPCChatAPI.Start(npc, line);
            return true;
        }

        LuxScriptScript script;
        try
        {
            script = LuxScriptParser.Parse(FlowScriptLoader.ToSourceName(scriptFlowRelativePath), scriptText);
        }
        catch (Exception ex)
        {
            error = $"{ex.GetType().Name}: {ex.Message}";
            var line = new DialogueLine(() => $"[NpcTalk] 脚本解析失败：{ex.Message}", def.DefaultPortrait)
                .OnEnd(NPCChatAPI.Close);
            NPCChatAPI.Start(npc, line);
            return true;
        }

        if (!LuxScriptValidator.TryValidate(script, out string? validateError, out var warnings))
        {
            error = validateError;
            var line = new DialogueLine(() => $"[NpcTalk] 脚本校验失败：{validateError}", def.DefaultPortrait)
                .OnEnd(NPCChatAPI.Close);
            NPCChatAPI.Start(npc, line);
            return true;
        }

        if (warnings.Count > 0)
        {
            mod.Logger.Warn($"[NpcTalk] Lint warnings: {scriptFlowRelativePath} ({warnings.Count})");
            foreach (string w in warnings.Take(5))
                mod.Logger.Warn($"[NpcTalk] {w}");
        }

        var scriptCtx = new DialogueScriptContext(mod, npc, Main.LocalPlayer, def.DefaultPortrait);
        var ctx = new LuxScriptRuntimeContext(scriptCtx);
        var runner = new LuxScriptRunner(
            script,
            ctx,
            new DialogueLuxScriptActionInvoker(),
            new DialogueLuxScriptConditionEvaluator()
        );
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
            () => runner.CurrentYield.Kind == LuxScriptYieldKind.Text ? runner.CurrentYield.Text : string.Empty,
            () => def.DefaultPortrait
        );

        driver
            .WithOptions(() =>
            {
                if (runner.CurrentYield.Kind != LuxScriptYieldKind.Choice)
                    return Array.Empty<Func<string>>();
                return runner.CurrentYield.Options.Select(o => (Func<string>)(() => o)).ToArray();
            })
            .OnSelect(runner.SelectOption)
            .OnEnd(() =>
            {
                runner.Advance();
                if (runner.EndStatus == LuxScriptEndStatus.Faulted)
                {
                    mod.Logger.Warn($"[NpcTalk] Runtime error: {scriptFlowRelativePath} ({runner.LastError})");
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

