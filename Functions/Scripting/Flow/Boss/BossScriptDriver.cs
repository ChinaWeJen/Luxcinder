#nullable enable
using System;
using Luxcinder.Functions.Scripting.LuxScript;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Functions.Scripting.Flow.Boss;

public sealed class BossScriptDriver
{
    private readonly Mod _mod;
    private readonly IBossScriptHost _host;
    private readonly LuxScriptRunner _runner;

    private int _waitTicks;
    private bool _started;
    private bool _loggedFault;

    public BossScriptDriver(Mod mod, LuxScriptScript script, IBossScriptHost host)
    {
        _mod = mod ?? throw new ArgumentNullException(nameof(mod));
        _host = host ?? throw new ArgumentNullException(nameof(host));

        var ctx = new LuxScriptContext(mod, host.Npc, host.TargetPlayer, defaultPortraitPath: null);
        RuntimeContext = new LuxScriptRuntimeContext(ctx);
        _runner = new LuxScriptRunner(
            script ?? throw new ArgumentNullException(nameof(script)),
            RuntimeContext,
            new BossLuxScriptActionInvoker(host),
            new BossLuxScriptConditionEvaluator(host)
        );
    }

    public LuxScriptRuntimeContext RuntimeContext { get; }

    public bool IsActive => _started && !_runner.IsEnded;

    public bool HasFaulted => _runner.EndStatus == LuxScriptEndStatus.Faulted;

    public string? LastError => _runner.LastError;

    public void Tick()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        if (!_host.Npc.active)
            return;

        RuntimeContext.Context.Npc = _host.Npc;
        RuntimeContext.Context.Player = _host.TargetPlayer;

        if (!_started)
        {
            _started = true;
            _runner.Start("bossAI");
            CaptureYieldOrAutoAdvance();
            return;
        }

        if (_runner.IsEnded)
        {
            if (!_loggedFault && _runner.EndStatus == LuxScriptEndStatus.Faulted)
            {
                _loggedFault = true;
                _mod.Logger.Warn($"[BossScript] Faulted ({_host.Npc.type}): {_runner.LastError}");
            }
            return;
        }

        if (_waitTicks > 0)
        {
            _waitTicks--;
            if (_waitTicks <= 0)
            {
                _runner.Advance();
                CaptureYieldOrAutoAdvance();
            }
            return;
        }

        if (_runner.CurrentYield.Kind == LuxScriptYieldKind.Wait)
        {
            _waitTicks = Math.Max(0, _runner.CurrentYield.WaitTicks);
            if (_waitTicks <= 0)
            {
                _runner.Advance();
                CaptureYieldOrAutoAdvance();
            }
            return;
        }

        // Boss 脚本必须显式 wait；这里兜底：如果脚本没 yield（或 yield 了对话类），直接推进一次，避免卡死。
        _runner.Advance();
        CaptureYieldOrAutoAdvance();
    }

    private void CaptureYieldOrAutoAdvance()
    {
        if (_runner.IsEnded)
            return;

        if (_runner.CurrentYield.Kind == LuxScriptYieldKind.Wait)
        {
            _waitTicks = Math.Max(0, _runner.CurrentYield.WaitTicks);
            if (_waitTicks <= 0)
            {
                _runner.Advance();
                CaptureYieldOrAutoAdvance();
            }
            return;
        }

        if (_runner.CurrentYield.Kind == LuxScriptYieldKind.None)
        {
            _runner.Advance();
            CaptureYieldOrAutoAdvance();
            return;
        }

        // Boss 模式不接受对话 yield；直接 fault（用 cancel 会吞错）。
        _mod.Logger.Warn($"[BossScript] Unexpected yield kind: {_runner.CurrentYield.Kind}");
        _runner.Cancel();
    }
}
