#nullable enable
using System;
using System.IO;
using System.Linq;
using System.Text;
using Luxcinder.Functions.Flow.Scripting;
using Luxcinder.Functions.Flow;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Functions.NPCChat.Scripting;

public static class NPCChatScriptAPI
{
    public static void Start(
        NPC npc,
        Mod mod,
        string scriptPath,
        string entryLabel = "start",
        string? defaultAvatarPath = null,
        bool alsoToTerraChat = false,
        global::Luxcinder.Functions.Flow.FlowProfileFile? profile = null
    )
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

        // v2: only .luxflow (structured blocks + semicolons)
        if (!scriptPath.EndsWith(".luxflow", StringComparison.OrdinalIgnoreCase))
        {
            mod.Logger.Warn($"[FlowV2] Unsupported script extension: {scriptPath}");
            var line = new DialogueLine(() => $"[FlowV2] 仅支持 .luxflow 脚本：{scriptPath}", defaultAvatarPath)
                .OnEnd(NPCChatAPI.Close);
            NPCChatAPI.Start(npc, line);
            return;
        }

        LuxFlowV2Script v2;
        try
        {
            v2 = LuxFlowV2Parser.Parse(scriptPath, scriptText);
        }
        catch (Exception ex)
        {
            mod.Logger.Warn($"[FlowV2] Parse failed: {scriptPath} ({ex.GetType().Name}: {ex.Message})");
            var line = new DialogueLine(() => $"[FlowV2] 脚本解析失败：{ex.Message}", defaultAvatarPath)
                .OnEnd(NPCChatAPI.Close);
            NPCChatAPI.Start(npc, line);
            return;
        }

        var validationProfile = LuxFlowV2ValidationProfile.From(
            profile?.Actions?.Allow,
            profile?.Actions?.Aliases,
            profile?.RichText?.Functions
        );

        if (!LuxFlowV2Validator.TryValidate(v2, validationProfile, out string? validateError, out var warnings))
        {
            mod.Logger.Warn($"[FlowV2] Validate failed: {scriptPath} ({validateError})");
            var line = new DialogueLine(() => $"[FlowV2] 脚本校验失败：{validateError}", defaultAvatarPath)
                .OnEnd(NPCChatAPI.Close);
            NPCChatAPI.Start(npc, line);
            return;
        }

        if (warnings.Count > 0)
        {
            mod.Logger.Warn($"[FlowV2] Lint warnings: {scriptPath} ({warnings.Count})");
            foreach (string w in warnings.Take(5))
                mod.Logger.Warn($"[FlowV2] {w}");
            if (warnings.Count > 5)
                mod.Logger.Warn($"[FlowV2] ... +{warnings.Count - 5} more");
        }

        var flowCtx = new LuxFlowV2RuntimeContext(mod, npc, Main.LocalPlayer, defaultAvatarPath, profile);
        var allow = profile?.Actions?.Allow ?? new List<string>
        {
            "close",
            "mission.accept",
            "mission.complete",
            "ui.missionAcceptance",
            "player.giveItem",
        };
        var aliases = (IReadOnlyDictionary<string, string>?)profile?.Actions?.Aliases;

        var invoker = new LuxFlowV2ActionInvoker(allow, aliases);
        var runner = new LuxFlowV2Runner(v2, flowCtx, invoker);
        runner.Start(string.IsNullOrWhiteSpace(entryLabel) ? "start" : entryLabel);

        bool closedByRunner = false;
        void OnDialogueEnd()
        {
            if (closedByRunner || runner.IsEnded)
                return;
            runner.Cancel();
            NPCChatAPI.OnDialogueEnd -= OnDialogueEnd;
        }

        NPCChatAPI.OnDialogueEnd += OnDialogueEnd;

        string ResolveOptionLabel(LuxFlowV2ChoiceOption opt)
        {
            // Multi-locale blocks in scripts are deprecated; option label localization is driven by FlowLocalization.
            // Convention: use option.Id as the localization key (editor should generate stable, namespaced ids).
            string raw;
            if (FlowLocalizationStore.TryGetText(mod, opt.Id, out string localized))
                raw = localized;
            else
                raw = opt.Label.ResolveForCulture(
                    Terraria.Localization.Language.ActiveCulture.Name,
                    flowCtx.Profile?.LocaleAliases
                );
            return LuxFlowV2RichText.Render(raw, flowCtx);
        }

        var driver = new DialogueLine(
            () => runner.CurrentYield.Kind == LuxFlowV2YieldKind.Text ? runner.CurrentYield.Text : string.Empty,
            () => defaultAvatarPath
        );

        driver
            .WithOptions(() =>
            {
                if (runner.CurrentYield.Kind != LuxFlowV2YieldKind.Choice)      
                    return Array.Empty<Func<string>>();
                return runner.CurrentYield.Options
                    .Select(o => (Func<string>)(() => ResolveOptionLabel(o)))
                    .ToArray();
            })
            .OnSelect(runner.SelectOption)
            .OnEnter(() =>
            {
                if (alsoToTerraChat && runner.CurrentYield.Kind == LuxFlowV2YieldKind.Text)
                    Main.NewText(runner.CurrentYield.Text);
            })
            .OnEnd(() =>
            {
                runner.Advance();
                if (runner.EndStatus == LuxFlowV2EndStatus.Faulted)
                {
                    mod.Logger.Warn($"[FlowV2] Runtime error: {scriptPath} ({runner.LastError})");
                    Main.NewText($"[FlowV2] 脚本运行失败：{runner.LastError}");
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
