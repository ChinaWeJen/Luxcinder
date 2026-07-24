#nullable enable
using Luxcinder.Content.Projectiles.Bosses.FleshSacrificedFang;
using Luxcinder.Functions.Defs;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang;

public partial class FleshSacrificedFang
{
    private int _shipCooldownTicks;
    private bool _shipActive;
    private int _shipTimer;
    private float _shipAnchorX;
    private float _shipAmplitudePx;
    private int _shipPeriodTicks;
    private int _shipSwings;
    private int _shipSwingsDone;
    private int _shipVulnerableTicks;
    private float _shipVulnerableMultiplier;
    private int _shipOrbitCount;
    private float _shipOrbitRadiusPx;
    private float _shipOrbitAngularVel;
    private int _shipBusyTicks;

    private bool TryStartShip(FleshSacrificedFangSkillDef def, out bool started, out string? error)
    {
        error = null;
        started = false;

        if (!_isPhase2 || _phase2TransitionActive || _ambushActive || _shatterActive)
            return true;

        if (_shipActive || _shipCooldownTicks > 0)
            return true;

        _shipCooldownTicks = Math.Max(0, GetSkillInt(def, "cooldownTicks", fallback: 240));
        _shipBusyTicks = Math.Max(0, GetSkillInt(def, "busyTicks", fallback: 160));
        _shipPeriodTicks = Math.Clamp(GetSkillInt(def, "periodTicks", fallback: 40), 16, 120);
        _shipSwings = Math.Clamp(GetSkillInt(def, "swings", fallback: 3), 1, 6);
        _shipAmplitudePx = MathHelper.Clamp(GetSkillFloat(def, "amplitudeTiles", fallback: 10f), 2f, 30f) * 16f;
        _shipVulnerableTicks = Math.Max(0, GetSkillInt(def, "vulnerableTicks", fallback: 180));
        _shipVulnerableMultiplier = MathHelper.Clamp(GetSkillFloat(def, "vulnerableMultiplier", fallback: 1.5f), 1f, 5f);
        _shipOrbitCount = Math.Clamp(GetSkillInt(def, "orbitCount", fallback: 10), 0, 20);
        _shipOrbitRadiusPx = MathHelper.Clamp(GetSkillFloat(def, "orbitRadiusTiles", fallback: 6f), 1f, 18f) * 16f;
        _shipOrbitAngularVel = MathHelper.Clamp(GetSkillFloat(def, "orbitAngularVel", fallback: 0.18f), -1.2f, 1.2f);

        Player target = Main.player[NPC.target];
        _shipAnchorX = target.Center.X;

        _shipActive = true;
        _shipTimer = 0;
        _shipSwingsDone = 0;
        started = _shipBusyTicks > 0;

        _bossScriptStopMoving = true;
        CurrentState = AIState.Chasing;
        StateTimer = 0;
        NPC.netUpdate = true;
        return true;
    }

    private void UpdateShipSkill(Player target)
    {
        if (_shipCooldownTicks > 0)
            _shipCooldownTicks--;
        if (_shipBusyTicks > 0)
            _shipBusyTicks--;

        if (!_shipActive)
            return;

        _bossScriptStopMoving = true;
        CurrentState = AIState.Chasing;
        _skillImmediateVelocityXActive = true;

        _shipTimer++;
        if (_shipTimer % 30 == 0)
            _shipAnchorX = MathHelper.Lerp(_shipAnchorX, target.Center.X, 0.35f);

        float t = _shipTimer / (float)_shipPeriodTicks;
        float phase = t * MathHelper.TwoPi;
        float swing01 = MathF.Sin(phase);
        float desiredX = _shipAnchorX + swing01 * _shipAmplitudePx;

        float dx = desiredX - NPC.Center.X;
        _skillImmediateVelocityX = MathHelper.Clamp(dx * 0.35f, -28f, 28f);

        NPC.rotation = NPC.rotation.AngleTowards(swing01 * 0.18f, 0.10f);

        bool peak = MathF.Abs(swing01) > 0.985f;
        if (peak && _shipTimer % (_shipPeriodTicks / 2) == 0)
        {
            _shipSwingsDone++;
            if (Main.netMode != NetmodeID.Server)
            {
                for (int i = 0; i < 14; i++)
                {
                    Vector2 v = Main.rand.NextVector2CircularEdge(1f, 1f) * Main.rand.NextFloat(1.2f, 4.8f);
                    Dust d = Dust.NewDustPerfect(NPC.Center, DustID.Bone, v, Alpha: 120, Scale: Main.rand.NextFloat(1.0f, 1.5f));
                    d.noGravity = true;
                }
            }
        }

        if (_shipSwingsDone >= _shipSwings)
        {
            SpawnOrbitShards();
            ApplyVulnerability(_shipVulnerableTicks, _shipVulnerableMultiplier);

            _shipActive = false;
            _shipBusyTicks = 0;
            NPC.rotation = 0f;
            NPC.netUpdate = true;
        }
    }

    private void SpawnOrbitShards()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        if (_shipOrbitCount <= 0)
            return;

        int damage = Math.Max(1, NPC.damage);
        for (int i = 0; i < _shipOrbitCount; i++)
        {
            float a = (i / (float)_shipOrbitCount) * MathHelper.TwoPi;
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
                Main.projectile[p].localAI[0] = _shipOrbitRadiusPx;
                Main.projectile[p].localAI[1] = _shipOrbitAngularVel;
                Main.projectile[p].netUpdate = true;
            }
        }
    }
}

