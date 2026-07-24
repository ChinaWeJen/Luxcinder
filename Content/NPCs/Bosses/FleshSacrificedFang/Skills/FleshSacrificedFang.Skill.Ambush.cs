#nullable enable
using Luxcinder.Functions.Defs;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang;

public partial class FleshSacrificedFang
{
    private enum AmbushState
    {
        None = 0,
        Windup = 1,
        Stealth = 2,
        Charge = 3,
        Between = 4,
        FinalHop = 5,
        End = 6,
    }

    private bool _ambushActive;
    private AmbushState _ambushState;
    private int _ambushTimer;
    private int _ambushChargesRemaining;

    private int _ambushWindupTicks;
    private int _ambushStealthTicks;
    private int _ambushChargeTicks;
    private int _ambushBetweenTicks;
    private float _ambushChargeSpeedPxPerTick;
    private float _ambushTeleportRadiusPx;
    private float _ambushTeleportHalfAngleRadians;
    private int _ambushVulnerableTicks;
    private float _ambushVulnerableMultiplier;

    private bool TryStartAmbush(FleshSacrificedFangSkillDef def, out string? error)
    {
        error = null;

        if (_phase2TransitionActive)
        {
            error = "ambush cannot start during phase transition.";
            return false;
        }

        if (_ambushActive)
        {
            error = "ambush already active.";
            return false;
        }

        int windup = GetSkillInt(def, "windupTicks", fallback: 45);
        int stealth = GetSkillInt(def, "stealthTicks", fallback: 45);
        int charges = GetSkillInt(def, "charges", fallback: 3);
        int chargeTicks = GetSkillInt(def, "chargeTicks", fallback: 18);
        int betweenTicks = GetSkillInt(def, "betweenTicks", fallback: 14);
        float speedMph = GetSkillFloat(def, "chargeSpeedMph", fallback: 65f);
        float radiusTiles = GetSkillFloat(def, "teleportRadiusTiles", fallback: 22f);
        float halfAngleDeg = GetSkillFloat(def, "teleportHalfAngleDeg", fallback: 45f);
        int vulnTicks = GetSkillInt(def, "vulnerableTicks", fallback: 60 * 5);
        float vulnMult = GetSkillFloat(def, "vulnerableMultiplier", fallback: 1.5f);

        _ambushWindupTicks = Math.Max(10, windup);
        _ambushStealthTicks = Math.Max(10, stealth);
        _ambushChargesRemaining = Math.Clamp(charges, 1, 3);
        _ambushChargeTicks = Math.Max(6, chargeTicks);
        _ambushBetweenTicks = Math.Max(0, betweenTicks);
        _ambushChargeSpeedPxPerTick = MathHelper.Clamp(speedMph, 10f, 120f) * MphToPxPerTick;
        _ambushTeleportRadiusPx = MathHelper.Clamp(radiusTiles, 8f, 60f) * 16f;
        _ambushTeleportHalfAngleRadians = MathHelper.ToRadians(MathHelper.Clamp(halfAngleDeg, 5f, 90f));
        _ambushVulnerableTicks = Math.Max(0, vulnTicks);
        _ambushVulnerableMultiplier = MathHelper.Clamp(vulnMult, 1f, 5f);

        _ambushActive = true;
        _ambushState = AmbushState.Windup;
        _ambushTimer = 0;

        _bossScriptStopMoving = true;
        CurrentState = AIState.Chasing;
        StateTimer = 0;
        _hopTimer = 0;
        NPC.netUpdate = true;

        return true;
    }

    private void UpdateAmbushSkill(Player target)
    {
        if (!_ambushActive)
            return;

        _bossScriptStopMoving = true;
        CurrentState = AIState.Chasing;

        _ambushTimer++;

        switch (_ambushState)
        {
            case AmbushState.Windup:
            {
                _skillImmediateVelocityXActive = true;
                _skillImmediateVelocityX = 0f;

                NPC.rotation = NPC.rotation.AngleTowards(0f, 0.08f);

                if (_ambushTimer >= _ambushWindupTicks)
                {
                    _ambushState = AmbushState.Stealth;
                    _ambushTimer = 0;
                    NPC.netUpdate = true;
                }
                break;
            }

            case AmbushState.Stealth:
            {
                _skillImmediateVelocityXActive = true;
                _skillImmediateVelocityX = 0f;
                NPC.velocity = Vector2.Zero;

                NPC.dontTakeDamage = true;
                _hideHealthBar = true;
                NPC.alpha = 255;

                if (_ambushTimer == 10)
                {
                    if (TryFindAmbushTeleport(target, out Vector2 tp))
                        TeleportTo(tp);
                }

                if (_ambushTimer >= _ambushStealthTicks)
                {
                    NPC.dontTakeDamage = false;
                    NPC.alpha = 0;
                    _ambushState = AmbushState.Charge;
                    _ambushTimer = 0;
                    NPC.netUpdate = true;
                }
                break;
            }

            case AmbushState.Charge:
            {
                if (_ambushChargesRemaining <= 1)
                {
                    StartHop(target);
                    _ambushChargesRemaining = 0;
                    _ambushState = AmbushState.FinalHop;
                    _ambushTimer = 0;
                    NPC.netUpdate = true;
                    break;
                }

                float dir = MathF.Sign(target.Center.X - NPC.Center.X);
                if (dir == 0f)
                    dir = Main.rand.NextBool() ? 1f : -1f;

                _skillImmediateVelocityXActive = true;
                _skillImmediateVelocityX = dir * _ambushChargeSpeedPxPerTick;

                if (_ambushTimer >= _ambushChargeTicks)
                {
                    _ambushChargesRemaining--;
                    _ambushState = AmbushState.Between;
                    _ambushTimer = 0;
                    NPC.netUpdate = true;
                }
                break;
            }

            case AmbushState.Between:
            {
                _skillImmediateVelocityXActive = true;
                _skillImmediateVelocityX = 0f;

                if (_ambushTimer >= _ambushBetweenTicks)
                {
                    _ambushState = AmbushState.Charge;
                    _ambushTimer = 0;
                    NPC.netUpdate = true;
                }
                break;
            }

            case AmbushState.FinalHop:
            {
                if (_hopTimer <= 0)
                {
                    for (int i = 0; i < 18; i++)
                    {
                        Vector2 v = Main.rand.NextVector2CircularEdge(1f, 1f) * Main.rand.NextFloat(1.5f, 4.5f);
                        Dust d = Dust.NewDustPerfect(NPC.Bottom, DustID.Bone, v, Alpha: 120, Scale: Main.rand.NextFloat(1.0f, 1.5f));
                        d.noGravity = true;
                    }

                    ApplyVulnerability(_ambushVulnerableTicks, _ambushVulnerableMultiplier);

                    _ambushState = AmbushState.End;
                    _ambushTimer = 0;
                    NPC.netUpdate = true;
                }
                break;
            }

            case AmbushState.End:
            default:
            {
                NPC.dontTakeDamage = false;
                NPC.alpha = 0;
                _hideHealthBar = false;
                _ambushActive = false;
                _ambushState = AmbushState.None;
                _ambushTimer = 0;
                NPC.netUpdate = true;
                break;
            }
        }
    }

    private bool TryFindAmbushTeleport(Player target, out Vector2 teleportPos)
    {
        teleportPos = NPC.Center;

        Vector2 forward;
        if (target.velocity.LengthSquared() > 0.25f)
            forward = Vector2.Normalize(target.velocity);
        else
            forward = Vector2.Normalize(target.Center - NPC.Center);

        if (forward.LengthSquared() < 0.001f)
            forward = Vector2.UnitX;

        float baseAngle = forward.ToRotation();
        for (int attempt = 0; attempt < 18; attempt++)
        {
            float ang = baseAngle + Main.rand.NextFloat(-_ambushTeleportHalfAngleRadians, _ambushTeleportHalfAngleRadians);
            float r = _ambushTeleportRadiusPx * Main.rand.NextFloat(0.92f, 1.08f);
            Vector2 p = target.Center + ang.ToRotationVector2() * r;

            p.X = MathHelper.Clamp(p.X, 160f, Main.maxTilesX * 16f - 160f);
            p.Y = MathHelper.Clamp(p.Y, 160f, Main.maxTilesY * 16f - 160f);

            if (!Collision.SolidCollision(p - new Vector2(NPC.width / 2f, NPC.height / 2f), NPC.width, NPC.height))
            {
                teleportPos = p;
                return true;
            }
        }

        return false;
    }

    private void TeleportTo(Vector2 center)
    {
        NPC.Center = center;
        NPC.velocity = Vector2.Zero;
        _legsInitialized = false;
        _supportInitialized = false;
        _clearanceInitialized = false;
        _vxDynamicsInitialized = false;
    }
}

