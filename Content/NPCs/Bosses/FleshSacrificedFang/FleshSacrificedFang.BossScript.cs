#nullable enable
using System;
using System.IO;
using System.Text.Json;
using Luxcinder.Functions.Defs;
using Luxcinder.Functions.Flow.Boss;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang;

public partial class FleshSacrificedFang
{
    private const string BossScriptId = "FleshSacrificedFang";

    private const int ScriptAttackRangeExitDebounceTicks = 12;
    private const int ScriptAttackRangeEnterDebounceTicks = 6;

    private bool _bossScriptInitialized;
    private BossScriptDriver? _bossScript;
    private bool _bossScriptNetDriven;
    private string _bossScriptPhaseId = "p1";
    private float _bossScriptChaseSpeedFactor = 1f;
    private bool _bossScriptStopMoving;
    private int _bossScriptSprayRemaining;
    private int _bossScriptSprayCooldown;
    private int _bossScriptSprayIntervalTicks = 4;
    private int _bossScriptSprayShotsPerBurst = 1;

    private bool _scriptInAttackRange = true;
    private int _scriptCanHitStreak;
    private int _scriptCantHitStreak;
    private int _scriptOutOfAttackRangeTicks;

    private sealed record BossBusySkill(string SkillId, Func<bool> IsDone);

    private BossBusySkill? _bossScriptBusySkill;

    private int _bossDefRefreshCooldown;
    private FleshSacrificedFangBossDefFile? _bossDef;

    public override void SendExtraAI(BinaryWriter writer)
    {
        writer.Write(IsBossScriptDriven);
        writer.Write(_bossScriptChaseSpeedFactor);
        writer.Write(_bossScriptStopMoving);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        _bossScriptNetDriven = reader.ReadBoolean();
        _bossScriptChaseSpeedFactor = reader.ReadSingle();
        _bossScriptStopMoving = reader.ReadBoolean();
    }

    private bool IsBossScriptDriven => _bossScript?.IsActive == true;

    NPC IBossScriptHost.Npc => NPC;

    Player IBossScriptHost.TargetPlayer => Main.player[NPC.target];

    bool IBossScriptHost.IsPlayerInAttackRange => _scriptInAttackRange;

    bool IBossScriptHost.IsPlayerOutOfAttackRange => !_scriptInAttackRange;

    int IBossScriptHost.OutOfAttackRangeTicks => _scriptOutOfAttackRangeTicks;

    string IBossScriptHost.PhaseId => _bossScriptPhaseId;

    bool IBossScriptHost.IsBusy => _bossScriptBusySkill != null;

    string? IBossScriptHost.BusySkillId => _bossScriptBusySkill?.SkillId;

    void IBossScriptHost.SetPhase(string phaseId)
    {
        _bossScriptPhaseId = (phaseId ?? string.Empty).Trim();
        if (_bossScriptPhaseId.Length == 0)
            _bossScriptPhaseId = "p1";
    }

    void IBossScriptHost.SetChaseSpeed(string speedId)
    {
        _bossScriptStopMoving = false;
        string s = (speedId ?? string.Empty).Trim();

        float factor = 1f;
        if (_bossDef != null &&
            _bossDef.ChaseSpeedFactors != null &&
            _bossDef.ChaseSpeedFactors.TryGetValue(string.IsNullOrWhiteSpace(s) ? "normal" : s, out float defFactor))
        {
            factor = defFactor;
        }
        else
        {
            factor =
                s.Equals("fast", StringComparison.OrdinalIgnoreCase) ? 1.45f :
                s.Equals("slow", StringComparison.OrdinalIgnoreCase) ? 0.75f :
                1f;
        }
        _bossScriptChaseSpeedFactor = factor;
        NPC.netUpdate = true;

        if (_hopTimer <= 0 &&
            CurrentState != AIState.SlashWindup &&
            CurrentState != AIState.Slashing &&
            CurrentState != AIState.SlashRecover)
        {
            CurrentState = AIState.Chasing;
            StateTimer = 0;
            NPC.netUpdate = true;
        }
    }

    void IBossScriptHost.StopMoving()
    {
        _bossScriptStopMoving = true;
        NPC.netUpdate = true;
    }

    void IBossScriptHost.StartSlash(string handId)
    {
        if (_hopTimer > 0)
            return;

        if (CurrentState != AIState.Chasing)
            return;

        ConsumeSlashOverridesOrDefaults();

        Player target = Main.player[NPC.target];
        int hand = ResolveScriptHand(handId, target);

        AttackHand = hand;
        CurrentState = AIState.SlashWindup;
        StateTimer = 0;
        _hitThisSwing = false;
        _pendingChase = false;
        _bossScriptSprayShotsPerBurst = 1;
        NPC.netUpdate = true;
    }

    void IBossScriptHost.StartHop()
    {
        if (_hopTimer > 0)
            return;
        StartHop(Main.player[NPC.target]);
        _scriptOutOfAttackRangeTicks = 0;
        _bossScriptSprayShotsPerBurst = 1;
        NPC.netUpdate = true;
    }

    void IBossScriptHost.StartSpray(int shotCount, int intervalTicks, int shotsPerBurst)
    {
        _bossScriptSprayRemaining = Math.Max(0, shotCount);
        int configured = _bossDef?.SprayDefaultIntervalTicks ?? 4;
        int resolvedInterval = intervalTicks > 0 ? intervalTicks : configured;
        _bossScriptSprayIntervalTicks = Math.Max(1, resolvedInterval);
        _bossScriptSprayShotsPerBurst = Math.Max(1, shotsPerBurst);
        _bossScriptSprayCooldown = 0;
    }

    bool IBossScriptHost.TryCastSkill(string skillId, out string? error)
    {
        error = null;

        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            error = "skill.cast 只能由服务器权威执行。";
            return false;
        }

        string id = (skillId ?? string.Empty).Trim();
        if (id.Length == 0)
        {
            error = "skill.cast skillId is empty.";
            return false;
        }

        if (_bossScriptBusySkill != null)
        {
            error = $"skill.cast rejected: boss is busy ({_bossScriptBusySkill.SkillId}).";
            return false;
        }

        if (_bossDef?.Skills == null || _bossDef.Skills.Count == 0)
        {
            error = "BossDef missing 'skills' table.";
            return false;
        }

        if (!TryGetSkillDef(_bossDef, id, out FleshSacrificedFangSkillDef? def) || def == null)
        {
            error = $"Unknown skillId: {id}";
            return false;
        }

        if (!TryStartBossScriptSkillFromDef(id, def, out Func<bool>? doneCheck, out error))
            return false;

        if (doneCheck != null)
            _bossScriptBusySkill = new BossBusySkill(id, doneCheck);

        return true;
    }

    private bool TryStartBossScriptSkillFromDef(string skillId, FleshSacrificedFangSkillDef def, out Func<bool>? doneCheck, out string? error)
    {
        doneCheck = null;
        error = null;

        string type = (def.Type ?? string.Empty).Trim();
        if (type.Length == 0)
        {
            error = $"Skill '{skillId}' missing type.";
            return false;
        }

        switch (type.ToLowerInvariant())
        {
            case "slash":
            {
                string hand = GetSkillString(def, "hand", fallback: "auto");
                var before = CurrentState;
                ((IBossScriptHost)this).StartSlash(hand);
                bool started = CurrentState != before && CurrentState == AIState.SlashWindup;
                if (!started)
                {
                    error = $"Skill '{skillId}' cannot start now (state:{CurrentState}).";
                    return false;
                }

                doneCheck = () => CurrentState == AIState.Chasing;
                return true;
            }

            case "spray":
            {
                int shotCount = GetSkillInt(def, "shotCount", fallback: 0);
                int interval = GetSkillInt(def, "intervalTicks", fallback: 0);
                int shotsPerBurst = GetSkillInt(def, "shotsPerBurst", fallback: 1);
                ((IBossScriptHost)this).StartSpray(shotCount, interval, shotsPerBurst);

                if (_bossScriptSprayRemaining > 0)
                    doneCheck = () => _bossScriptSprayRemaining <= 0;
                return true;
            }

            case "hop":
            {
                int before = _hopTimer;
                ((IBossScriptHost)this).StartHop();
                bool started = _hopTimer > before;
                if (!started)
                {
                    error = $"Skill '{skillId}' cannot start now (hopTimer:{_hopTimer}).";
                    return false;
                }

                doneCheck = () => _hopTimer <= 0;
                return true;
            }

            case "phase2_transition":
            {
                if (!TryStartPhase2Transition(def, out error))
                    return false;

                doneCheck = () => !_phase2TransitionActive;
                return true;
            }

            case "ambush":
            {
                if (!TryStartAmbush(def, out error))
                    return false;

                doneCheck = () => !_ambushActive;
                return true;
            }

            case "tether":
            {
                if (!TryStartTetherShot(def, out bool started, out error))
                    return false;

                if (started)
                    doneCheck = () => _tetherBusyTicks <= 0;

                return true;
            }

            case "tether_lock":
            {
                if (!TryStartTetherLock(def, out bool started, out error))
                    return false;

                if (started)
                    doneCheck = () => _tetherBusyTicks <= 0;

                return true;
            }

            case "shatter":
            {
                if (!TryStartShatter(def, out bool started, out error))
                    return false;

                if (started)
                    doneCheck = () => !_shatterActive;

                return true;
            }

            case "ship":
            {
                if (!TryStartShip(def, out bool started, out error))
                    return false;

                if (started)
                    doneCheck = () => _shipBusyTicks <= 0;

                return true;
            }

            case "feast":
            {
                if (!TryStartFeast(def, out bool started, out error))
                    return false;

                if (started)
                    doneCheck = () => _feastBusyTicks <= 0;

                return true;
            }

            case "heavy_dual_slash":
            {
                if (!TryStartHeavyDualSlash(def, out bool started, out error))
                    return false;

                if (started)
                    doneCheck = () => _heavySlashBusyTicks <= 0;

                return true;
            }
        }

        error = $"Unsupported skill type: {type} (skill:{skillId})";
        return false;
    }

    private int ResolveScriptHand(string handId, Player target)
    {
        string s = (handId ?? string.Empty).Trim();
        if (s.Length == 0 || s.Equals("auto", StringComparison.OrdinalIgnoreCase))
            return SelectAttackHand(target);
        if (s.Equals("left", StringComparison.OrdinalIgnoreCase) || s.Equals("l", StringComparison.OrdinalIgnoreCase) || s == "0")
            return 0;
        if (s.Equals("right", StringComparison.OrdinalIgnoreCase) || s.Equals("r", StringComparison.OrdinalIgnoreCase) || s == "1")
            return 1;
        return SelectAttackHand(target);
    }

    private void UpdateBossScriptBusySkill(bool scriptDriven)
    {
        if (!scriptDriven || !IsBossScriptDriven)
        {
            _bossScriptBusySkill = null;
            return;
        }

        if (_bossScriptBusySkill == null)
            return;

        if (_bossScriptBusySkill.IsDone())
            _bossScriptBusySkill = null;
    }

    private static bool TryGetSkillDef(FleshSacrificedFangBossDefFile bossDef, string skillId, out FleshSacrificedFangSkillDef? def)
    {
        def = null;
        if (bossDef.Skills == null)
            return false;

        if (bossDef.Skills.TryGetValue(skillId, out def) && def != null)
            return true;

        foreach ((string k, FleshSacrificedFangSkillDef v) in bossDef.Skills)
        {
            if (string.Equals(k, skillId, StringComparison.OrdinalIgnoreCase))
            {
                def = v;
                return true;
            }
        }

        return false;
    }

    private static string GetSkillString(FleshSacrificedFangSkillDef def, string key, string fallback)
    {
        if (def.Extra == null || !def.Extra.TryGetValue(key, out JsonElement e))
            return fallback;

        if (e.ValueKind == JsonValueKind.String)
            return (e.GetString() ?? fallback).Trim();

        if (e.ValueKind is JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False)
            return e.ToString() ?? fallback;

        return fallback;
    }

    private static int GetSkillInt(FleshSacrificedFangSkillDef def, string key, int fallback)
    {
        if (def.Extra == null || !def.Extra.TryGetValue(key, out JsonElement e))
            return fallback;

        if (e.ValueKind == JsonValueKind.Number && e.TryGetInt32(out int n))
            return n;

        if (e.ValueKind == JsonValueKind.String && int.TryParse(e.GetString(), out int s))
            return s;

        return fallback;
    }

    private static float GetSkillFloat(FleshSacrificedFangSkillDef def, string key, float fallback)
    {
        if (def.Extra == null || !def.Extra.TryGetValue(key, out JsonElement e))
            return fallback;

        if (e.ValueKind == JsonValueKind.Number && e.TryGetSingle(out float n))
            return n;

        if (e.ValueKind == JsonValueKind.Number && e.TryGetDouble(out double dn))
            return (float)dn;

        if (e.ValueKind == JsonValueKind.String && float.TryParse(e.GetString(), out float s))
            return s;

        return fallback;
    }

    private void UpdateBossScriptSpray(float supportGroundY)
    {
        if (_bossScriptSprayRemaining <= 0)
            return;

        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        if (float.IsNaN(supportGroundY))
            return;

        if (_bossScriptSprayCooldown > 0)
        {
            _bossScriptSprayCooldown--;
            return;
        }

        int shots = Math.Clamp(_bossScriptSprayShotsPerBurst, 1, _bossScriptSprayRemaining);
        for (int i = 0; i < shots; i++)
            TryShootIchorSpray(supportGroundY);

        _bossScriptSprayRemaining = Math.Max(0, _bossScriptSprayRemaining - shots);
        _bossScriptSprayCooldown = _bossScriptSprayIntervalTicks;
    }

    private void RefreshBossDefIfNeeded()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        if (_bossDefRefreshCooldown > 0)
        {
            _bossDefRefreshCooldown--;
            return;
        }

        _bossDefRefreshCooldown = 60;

        if (!FleshSacrificedFangBossDefStore.TryGet(Mod, out FleshSacrificedFangBossDefFile? def, out _))
            return;

        _bossDef = def;

        if (_bossScript != null)
        {
            _bossScript.RuntimeContext.Context.Vars["phase2HpPct"] = def!.Phase2HpPct;
        }

        _bossScriptSprayIntervalTicks = Math.Max(1, def!.SprayDefaultIntervalTicks);
    }

    private void UpdateScriptAttackRangeState(Player target)
    {
        if (target == null || !target.active || target.dead)
        {
            _scriptInAttackRange = true;
            _scriptCanHitStreak = 0;
            _scriptCantHitStreak = 0;
            _scriptOutOfAttackRangeTicks = 0;
            return;
        }

        if (_hopTimer > 0)
            return;

        bool canHitEither =
            CanHitTargetTheoretically(target, 0) ||
            CanHitTargetTheoretically(target, 1);

        if (_scriptInAttackRange)
        {
            if (canHitEither)
            {
                _scriptCanHitStreak = Math.Min(600, _scriptCanHitStreak + 1);
                _scriptCantHitStreak = 0;
                _scriptOutOfAttackRangeTicks = 0;
                return;
            }

            _scriptCantHitStreak = Math.Min(600, _scriptCantHitStreak + 1);
            _scriptCanHitStreak = 0;
            if (_scriptCantHitStreak >= ScriptAttackRangeExitDebounceTicks)
            {
                _scriptInAttackRange = false;
                _scriptOutOfAttackRangeTicks = 0;
            }
            return;
        }

        if (!canHitEither)
        {
            _scriptCanHitStreak = 0;
            _scriptCantHitStreak = Math.Min(600, _scriptCantHitStreak + 1);
            _scriptOutOfAttackRangeTicks = Math.Min(60 * 60, _scriptOutOfAttackRangeTicks + 1);
            return;
        }

        _scriptCanHitStreak = Math.Min(600, _scriptCanHitStreak + 1);
        _scriptCantHitStreak = 0;
        if (_scriptCanHitStreak >= ScriptAttackRangeEnterDebounceTicks)
        {
            _scriptInAttackRange = true;
            _scriptOutOfAttackRangeTicks = 0;
        }
    }

    private void ForceDespawnDueToBossScriptError(string? error)
    {
        if (Main.netMode != NetmodeID.Server)
        {
            string msg = $"[BossScript] {BossScriptId} 脚本错误：{error}";
            if (msg.Length > 220)
                msg = msg[..220] + "...";
            Main.NewText(msg, 255, 60, 60);
        }

        NPC.dontTakeDamage = true;
        NPC.active = false;
        NPC.netUpdate = true;
    }
}
