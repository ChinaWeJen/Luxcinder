#nullable enable
using System;
using System.Collections.Generic;
using Luxcinder.Functions.Scripting.LuxScript;

namespace Luxcinder.Functions.Scripting.Flow.Boss;

public sealed class BossLuxScriptActionInvoker : ILuxScriptActionInvoker
{
    private readonly IBossScriptHost _host;

    public BossLuxScriptActionInvoker(IBossScriptHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
    }

    public bool TryInvoke(LuxScriptRuntimeContext ctx, string name, IReadOnlyList<LuxScriptArg> args, out string? error)
    {
        error = null;
        string n = (name ?? string.Empty).Trim();
        if (n.Length == 0)
        {
            error = "Empty action name.";
            return false;
        }

        args ??= Array.Empty<LuxScriptArg>();

        try
        {
            switch (n.ToLowerInvariant())
            {
                case "skill.cast":
                    if (args.Count < 1)
                    {
                        error = "skill.cast requires 1 arg: skillId (identifier).";
                        return false;
                    }
                    if (args[0].Kind != LuxScriptArgKind.Identifier)
                    {
                        error = "skill.cast skillId 必须是裸标识符（不要加引号）。";
                        return false;
                    }
                    return _host.TryCastSkill(args[0].Text, out error);

                case "phase.set":
                    if (args.Count < 1)
                    {
                        error = "phase.set requires 1 arg: phaseId.";
                        return false;
                    }
                    _host.SetPhase(args[0].Text);
                    return true;

                case "move.chase":
                    _host.SetChaseSpeed(args.Count >= 1 ? args[0].Text : "normal");
                    return true;

                case "move.stop":
                    _host.StopMoving();
                    return true;

                case "attack.slash":
                    _host.StartSlash(args.Count >= 1 ? args[0].Text : "auto");
                    return true;

                case "move.hop":
                    _host.StartHop();
                    return true;

                case "shoot.spray":
                    if (args.Count < 1)
                    {
                        error = "shoot.spray requires at least 1 arg: shotCount (int).";
                        return false;
                    }
                    if (!int.TryParse(args[0].Text, out int count) || count < 0)
                    {
                        error = $"shoot.spray shotCount must be >=0 int, got: {args[0].Text}";
                        return false;
                    }
                    int interval = 0;
                    if (args.Count >= 2 && !string.IsNullOrWhiteSpace(args[1].Text))
                    {
                        if (!int.TryParse(args[1].Text, out interval) || interval < 1)
                        {
                            error = $"shoot.spray intervalTicks must be >=1 int, got: {args[1].Text}";
                            return false;
                        }
                    }
                    int shotsPerBurst = 1;
                    if (args.Count >= 3 && !string.IsNullOrWhiteSpace(args[2].Text))
                    {
                        if (!int.TryParse(args[2].Text, out shotsPerBurst) || shotsPerBurst < 1)
                        {
                            error = $"shoot.spray shotsPerBurst must be >=1 int, got: {args[2].Text}";
                            return false;
                        }
                    }
                    _host.StartSpray(count, interval, shotsPerBurst);
                    return true;
            }
        }
        catch (Exception ex)
        {
            error = $"{ex.GetType().Name}: {ex.Message}";
            return false;
        }

        error = $"Unknown boss action: {n}";
        return false;
    }
}
