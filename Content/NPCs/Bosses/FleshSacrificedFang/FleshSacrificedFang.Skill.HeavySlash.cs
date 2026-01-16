#nullable enable
using Luxcinder.Functions.Defs;
using Luxcinder.Functions.Flow.Boss;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang;

public partial class FleshSacrificedFang
{
    private enum HeavySlashState
    {
        None = 0,
        Left = 1,
        WaitLeft = 2,
        Right = 3,
        WaitRight = 4,
        End = 5,
    }

    private int _heavySlashCooldownTicks;
    private int _heavySlashBusyTicks;
    private bool _heavySlashActive;
    private HeavySlashState _heavySlashState;
    private int _heavySlashTimer;
    private int _heavySlashWindupOverrideTicks;
    private float _heavySlashDamageMultiplier;

    private bool TryStartHeavyDualSlash(FleshSacrificedFangSkillDef def, out bool started, out string? error)
    {
        error = null;
        started = false;

        if (_phase2TransitionActive || _ambushActive || _shatterActive || _shipActive || _feastActive)
            return true;

        if (_heavySlashActive || _heavySlashCooldownTicks > 0)
            return true;

        if (_hopTimer > 0 || CurrentState != AIState.Chasing)
            return true;

        _heavySlashCooldownTicks = System.Math.Max(0, GetSkillInt(def, "cooldownTicks", fallback: 240));
        _heavySlashBusyTicks = System.Math.Max(0, GetSkillInt(def, "busyTicks", fallback: 160));
        _heavySlashWindupOverrideTicks = System.Math.Max(1, GetSkillInt(def, "windupTicks", fallback: 140));
        _heavySlashDamageMultiplier = MathHelper.Clamp(GetSkillFloat(def, "damageMultiplier", fallback: 1.8f), 1f, 5f);

        _heavySlashActive = true;
        _heavySlashState = HeavySlashState.Left;
        _heavySlashTimer = 0;
        started = _heavySlashBusyTicks > 0;
        NPC.netUpdate = true;
        return true;
    }

    private void UpdateHeavyDualSlashSkill()
    {
        if (_heavySlashCooldownTicks > 0)
            _heavySlashCooldownTicks--;
        if (_heavySlashBusyTicks > 0)
            _heavySlashBusyTicks--;

        if (!_heavySlashActive)
            return;

        _bossScriptStopMoving = true;
        _skillImmediateVelocityXActive = true;
        _skillImmediateVelocityX = 0f;

        _heavySlashTimer++;

        switch (_heavySlashState)
        {
            case HeavySlashState.Left:
                ArmNextSlashOverrides(_heavySlashWindupOverrideTicks, _heavySlashDamageMultiplier);
                ((IBossScriptHost)this).StartSlash("left");
                _heavySlashState = HeavySlashState.WaitLeft;
                _heavySlashTimer = 0;
                NPC.netUpdate = true;
                break;

            case HeavySlashState.WaitLeft:
                if (CurrentState == AIState.Chasing)
                {
                    _heavySlashState = HeavySlashState.Right;
                    _heavySlashTimer = 0;
                    NPC.netUpdate = true;
                }
                break;

            case HeavySlashState.Right:
                ArmNextSlashOverrides(_heavySlashWindupOverrideTicks, _heavySlashDamageMultiplier);
                ((IBossScriptHost)this).StartSlash("right");
                _heavySlashState = HeavySlashState.WaitRight;
                _heavySlashTimer = 0;
                NPC.netUpdate = true;
                break;

            case HeavySlashState.WaitRight:
                if (CurrentState == AIState.Chasing)
                {
                    _heavySlashState = HeavySlashState.End;
                    _heavySlashTimer = 0;
                    NPC.netUpdate = true;
                }
                break;

            case HeavySlashState.End:
            default:
                _heavySlashActive = false;
                _heavySlashState = HeavySlashState.None;
                _heavySlashTimer = 0;
                _heavySlashBusyTicks = 0;
                NPC.netUpdate = true;
                break;
        }
    }
}
