#nullable enable
using System;
using Luxcinder.Common;
using Luxcinder.Functions.Flow;
using Luxcinder.Functions.LuxScript;
using Terraria.ModLoader;

namespace Luxcinder.Functions.Flow.Boss;

public static class BossScriptService
{
    public static bool TryCreate(
        Mod mod,
        string bossId,
        IBossScriptHost host,
        out BossScriptDriver? driver,
        out string? error
    )
    {
        driver = null;
        error = null;

        if (mod == null || host == null || string.IsNullOrWhiteSpace(bossId))
        {
            error = "Invalid args.";
            return false;
        }

        string legacyFlowRel = $"Scripts/Boss/{bossId}.luxscript";
        string flowRel = TryGetDefaultScriptPath(host) ?? legacyFlowRel;

        string? text;
        string? legacyError = null;
        if (!FlowScriptLoader.TryLoad(mod, flowRel, out text, out error) || text == null)
        {
            if (!string.Equals(flowRel, legacyFlowRel, StringComparison.OrdinalIgnoreCase) &&
                FlowScriptLoader.TryLoad(mod, legacyFlowRel, out text, out legacyError) &&
                text != null)
            {
                flowRel = legacyFlowRel;
            }
            else
            {
                if (!string.IsNullOrWhiteSpace(legacyError))
                    error = $"{error} | legacy: {legacyError}";
                return false;
            }
        }

        LuxScriptScript script;
        try
        {
            script = LuxScriptParser.Parse(FlowScriptLoader.ToSourceName(flowRel), text);
        }
        catch (Exception ex)
        {
            error = $"Parse failed: {ex.GetType().Name}: {ex.Message}";
            return false;
        }

        if (!LuxScriptValidator.TryValidate(script, out string? validateError, out var warnings))
        {
            error = $"Validate failed: {validateError}";
            return false;
        }

        if (warnings.Count > 0)
        {
            mod.Logger.Info($"[BossScript] Lint warnings: {flowRel} ({warnings.Count})");
            foreach (string w in warnings.Count > 5 ? warnings.GetRange(0, 5) : warnings)
                mod.Logger.Info($"[BossScript] {w}");
        }

        try
        {
            driver = new BossScriptDriver(mod, script, host);
            return true;
        }
        catch (Exception ex)
        {
            error = $"{ex.GetType().Name}: {ex.Message}";
            driver = null;
            return false;
        }
    }

    private static string? TryGetDefaultScriptPath(IBossScriptHost host)
    {
        Type? t = host.Npc?.ModNPC?.GetType();
        if (t == null)
            return null;

        return ContentPathConventions.TryGetContentRelativePath(t, $"{t.Name}.luxscript", out string? rel, out _)
            ? rel
            : null;
    }
}

