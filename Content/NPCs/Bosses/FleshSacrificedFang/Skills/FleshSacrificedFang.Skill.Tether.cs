#nullable enable
using Luxcinder.Content.Projectiles.Bosses.FleshSacrificedFang;
using Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang.LinkedEntities;
using Luxcinder.Functions.Defs;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang;

public partial class FleshSacrificedFang
{
    private int _tetherCooldownTicks;
    private int _tetherBusyTicks;

    private bool TryStartTetherShot(FleshSacrificedFangSkillDef def, out bool started, out string? error)
    {
        error = null;
        started = false;

        if (!_isPhase2 || _phase2TransitionActive || _ambushActive)
            return true;

        if (_tetherCooldownTicks > 0)
            return true;

        int fangCount = Math.Clamp(GetSkillInt(def, "fangCount", fallback: 3), 1, 6);
        int cooldown = Math.Max(0, GetSkillInt(def, "cooldownTicks", fallback: 240));
        int busyTicks = Math.Max(0, GetSkillInt(def, "busyTicks", fallback: 45));
        float speedFactor = GetSkillFloat(def, "speedFactor", fallback: 0.010f);
        float minSpeed = GetSkillFloat(def, "minSpeed", fallback: 10f);
        float maxSpeed = GetSkillFloat(def, "maxSpeed", fallback: 28f);
        float radiusTiles = GetSkillFloat(def, "radiusTiles", fallback: 18f);
        int dotDps = Math.Clamp(GetSkillInt(def, "dotDps", fallback: 20), 0, 200);
        float spreadDeg = GetSkillFloat(def, "spreadDeg", fallback: 12f);

        if (Main.netMode == NetmodeID.MultiplayerClient)
            return true;

        int tetherType = ModContent.NPCType<FleshGutTether>();
        int existing = 0;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (!n.active || n.type != tetherType)
                continue;
            if ((int)n.ai[0] != NPC.whoAmI)
                continue;
            existing++;
        }
        if (existing >= 3)
        {
            _tetherCooldownTicks = Math.Max(0, cooldown / 2);
            return true;
        }

        Player target = Main.player[NPC.target];
        float dist = Vector2.Distance(NPC.Center, target.Center);
        float baseSpeed = MathHelper.Clamp(dist * speedFactor, minSpeed, maxSpeed);

        Vector2 to = target.Center - NPC.Center;
        Vector2 baseDir = to.LengthSquared() < 0.001f ? Vector2.UnitX : Vector2.Normalize(to);

        int damage = Math.Max(1, NPC.damage);
        float spreadRad = MathHelper.ToRadians(MathHelper.Clamp(spreadDeg, 0f, 60f));

        for (int i = 0; i < fangCount; i++)
        {
            float t = fangCount <= 1 ? 0f : (i / (float)(fangCount - 1)) * 2f - 1f;
            float ang = baseDir.ToRotation() + t * spreadRad;
            Vector2 v = ang.ToRotationVector2() * baseSpeed;
            v.Y -= 6.0f;

            int p = Projectile.NewProjectile(
                NPC.GetSource_FromAI(),
                NPC.Center,
                v,
                ModContent.ProjectileType<FleshGutFang>(),
                damage,
                0f,
                Main.myPlayer,
                NPC.whoAmI,
                radiusTiles
            );
            if (p >= 0 && p < Main.maxProjectiles)
            {
                Main.projectile[p].localAI[0] = dotDps;
                Main.projectile[p].netUpdate = true;
            }
        }

        _tetherCooldownTicks = cooldown;
        _tetherBusyTicks = busyTicks;
        started = _tetherBusyTicks > 0;
        return true;
    }

    private void UpdateTetherShotSkill()
    {
        if (_tetherCooldownTicks > 0)
            _tetherCooldownTicks--;
        if (_tetherBusyTicks > 0)
            _tetherBusyTicks--;
    }

    private bool TryStartTetherLock(FleshSacrificedFangSkillDef def, out bool started, out string? error)
    {
        error = null;
        started = false;

        if (!_isPhase2 || _phase2TransitionActive || _ambushActive || _shatterActive || _shipActive || _feastActive)
            return true;

        if (_tetherCooldownTicks > 0)
            return true;

        int cooldown = Math.Max(0, GetSkillInt(def, "cooldownTicks", fallback: 240));
        int busyTicks = Math.Max(0, GetSkillInt(def, "busyTicks", fallback: 60));
        float radiusTiles = GetSkillFloat(def, "radiusTiles", fallback: 18f);
        int dotDps = Math.Clamp(GetSkillInt(def, "dotDps", fallback: 0), 0, 200);

        if (Main.netMode == NetmodeID.MultiplayerClient)
            return true;

        int tetherType = ModContent.NPCType<FleshGutTether>();
        int existing = 0;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (!n.active || n.type != tetherType)
                continue;
            if ((int)n.ai[0] != NPC.whoAmI)
                continue;
            existing++;
        }
        if (existing >= 3)
        {
            _tetherCooldownTicks = Math.Max(0, cooldown / 2);
            return true;
        }

        Player target = Main.player[NPC.target];
        int idx = NPC.NewNPC(
            NPC.GetSource_FromAI(),
            (int)target.Center.X,
            (int)target.Center.Y,
            tetherType,
            0,
            NPC.whoAmI,
            target.whoAmI,
            radiusTiles,
            dotDps
        );
        if (idx >= 0 && idx < Main.maxNPCs)
            Main.npc[idx].netUpdate = true;

        _tetherCooldownTicks = cooldown;
        _tetherBusyTicks = busyTicks;
        started = _tetherBusyTicks > 0;
        return true;
    }
}
