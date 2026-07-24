#nullable enable
using Luxcinder.Content.Projectiles.Bosses.FleshSacrificedFang;
using Luxcinder.Functions.Defs;
using Luxcinder.Functions.Flow.Boss;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang;

public partial class FleshSacrificedFang
{
    private enum FeastState
    {
        None = 0,
        LeftSlash = 1,
        WaitLeft = 2,
        RightSlash = 3,
        WaitRight = 4,
        Orbit = 5,
        End = 6,
    }

    private int _feastCooldownTicks;
    private int _feastBusyTicks;
    private bool _feastActive;
    private FeastState _feastState;
    private int _feastTimer;

    private int _feastOrbitCount;
    private float _feastOrbitRadiusPx;
    private float _feastOrbitAngularVel;
    private int _feastVulnerableTicks;
    private float _feastVulnerableMultiplier;

    private bool TryStartFeast(FleshSacrificedFangSkillDef def, out bool started, out string? error)
    {
        error = null;
        started = false;

        if (_phase2TransitionActive || _ambushActive || _shatterActive || _shipActive)
            return true;

        if (_feastActive || _feastCooldownTicks > 0)
            return true;

        if (_hopTimer > 0 || CurrentState != AIState.Chasing)
            return true;

        _feastCooldownTicks = Math.Max(0, GetSkillInt(def, "cooldownTicks", fallback: 240));
        _feastBusyTicks = Math.Max(0, GetSkillInt(def, "busyTicks", fallback: 140));

        _feastOrbitCount = Math.Clamp(GetSkillInt(def, "orbitCount", fallback: 12), 0, 24);
        _feastOrbitRadiusPx = MathHelper.Clamp(GetSkillFloat(def, "orbitRadiusTiles", fallback: 7f), 1f, 20f) * 16f;
        _feastOrbitAngularVel = MathHelper.Clamp(GetSkillFloat(def, "orbitAngularVel", fallback: 0.20f), -1.2f, 1.2f);

        _feastVulnerableTicks = Math.Max(0, GetSkillInt(def, "vulnerableTicks", fallback: 300));
        _feastVulnerableMultiplier = MathHelper.Clamp(GetSkillFloat(def, "vulnerableMultiplier", fallback: 1.5f), 1f, 5f);

        _feastActive = true;
        _feastState = FeastState.LeftSlash;
        _feastTimer = 0;
        started = _feastBusyTicks > 0;

        _bossScriptStopMoving = true;
        NPC.netUpdate = true;
        return true;
    }

    private void UpdateFeastSkill()
    {
        if (_feastCooldownTicks > 0)
            _feastCooldownTicks--;
        if (_feastBusyTicks > 0)
            _feastBusyTicks--;

        if (!_feastActive)
            return;

        _bossScriptStopMoving = true;
        _skillImmediateVelocityXActive = true;
        _skillImmediateVelocityX = 0f;

        _feastTimer++;

        switch (_feastState)
        {
            case FeastState.LeftSlash:
                ((IBossScriptHost)this).StartSlash("left");
                _feastState = FeastState.WaitLeft;
                _feastTimer = 0;
                NPC.netUpdate = true;
                break;

            case FeastState.WaitLeft:
                if (CurrentState == AIState.Chasing)
                {
                    _feastState = FeastState.RightSlash;
                    _feastTimer = 0;
                    NPC.netUpdate = true;
                }
                break;

            case FeastState.RightSlash:
                ((IBossScriptHost)this).StartSlash("right");
                _feastState = FeastState.WaitRight;
                _feastTimer = 0;
                NPC.netUpdate = true;
                break;

            case FeastState.WaitRight:
                if (CurrentState == AIState.Chasing)
                {
                    _feastState = FeastState.Orbit;
                    _feastTimer = 0;
                    NPC.netUpdate = true;
                }
                break;

            case FeastState.Orbit:
                SpawnFeastOrbitShards();
                ApplyVulnerability(_feastVulnerableTicks, _feastVulnerableMultiplier);
                _feastState = FeastState.End;
                _feastTimer = 0;
                NPC.netUpdate = true;
                break;

            case FeastState.End:
            default:
                _feastActive = false;
                _feastState = FeastState.None;
                _feastTimer = 0;
                _feastBusyTicks = 0;
                NPC.netUpdate = true;
                break;
        }
    }

    private void SpawnFeastOrbitShards()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        if (_feastOrbitCount <= 0)
            return;

        int damage = Math.Max(1, NPC.damage);
        for (int i = 0; i < _feastOrbitCount; i++)
        {
            float a = (i / (float)_feastOrbitCount) * MathHelper.TwoPi;
            int p = Projectile.NewProjectile(
                NPC.GetSource_FromAI(),
                NPC.Center,
                Vector2.Zero,
                ModContent.ProjectileType<FleshBoneOrbitShard>(),
                damage,
                1f,
                Main.myPlayer,
                NPC.whoAmI,
                a
            );
            if (p >= 0 && p < Main.maxProjectiles)
            {
                Main.projectile[p].localAI[0] = _feastOrbitRadiusPx;
                Main.projectile[p].localAI[1] = _feastOrbitAngularVel;
                Main.projectile[p].timeLeft = 90;
                Main.projectile[p].netUpdate = true;
            }
        }

        if (Main.netMode != NetmodeID.Server)
        {
            for (int i = 0; i < 20; i++)
            {
                Vector2 v = Main.rand.NextVector2CircularEdge(1f, 1f) * Main.rand.NextFloat(1.5f, 6f);
                Dust d = Dust.NewDustPerfect(NPC.Center, DustID.Bone, v, Alpha: 120, Scale: Main.rand.NextFloat(1.1f, 1.7f));
                d.noGravity = true;
            }
        }
    }
}
