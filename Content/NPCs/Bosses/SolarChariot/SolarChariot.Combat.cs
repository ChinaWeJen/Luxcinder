using System;
using Luxcinder.Content.Effects;
using Luxcinder.Content.NPCs.Core.BossPhysics;
using Luxcinder.Content.NPCs.Bosses.SolarChariot.LinkedEntities;
using Luxcinder.Content.Projectiles.Bosses.SolarChariot;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.SolarChariot;

public sealed partial class SolarChariot
{
    private void FireSolarVolley(Player target, bool openingVolley)
    {
        if (!IsAuthority || target == null || !target.active || target.dead)
            return;

        int projectileType = openingVolley
            ? ModContent.ProjectileType<PA>()
            : ModContent.ProjectileType<PB>();
        int count = _phase >= 3 ? 9 : _phase == 2 ? 7 : 5;
        float speed = _phase >= 3 ? 13f : _phase == 2 ? 11.5f : 10f;
        float spread = _phase >= 3 ? 0.72f : 0.56f;
        int damage = Math.Max(1, (int)MathF.Round(NPC.defDamage * (_phase >= 3 ? 0.48f : 0.40f)));
        Vector2 aim = BossMotion.GetInterceptDirection(
            NPC.Center,
            target.Center,
            target.velocity,
            speed,
            maximumLeadTicks: 14f);

        for (int i = 0; i < count; i++)
        {
            float normalized = count == 1 ? 0.5f : i / (count - 1f);
            float angle = MathHelper.Lerp(-spread, spread, normalized);
            Vector2 origin = GetMuzzle(openingVolley, i);
            Vector2 velocity = aim.RotatedBy(angle) * speed;
            int projectileIndex = Projectile.NewProjectile(
                NPC.GetSource_FromAI(),
                origin,
                velocity,
                projectileType,
                damage,
                2.5f,
                Main.myPlayer,
                NPC.whoAmI + 1,
                openingVolley ? 0f : 1f);

            if (projectileIndex >= 0 && projectileIndex < Main.maxProjectiles)
                Main.projectile[projectileIndex].netUpdate = true;
        }
    }

    private void PlayBarrageShot(bool openingVolley)
    {
        SoundEngine.PlaySound(
            SoundID.Item12 with
            {
                Volume = openingVolley ? 0.85f : 0.65f,
                Pitch = openingVolley ? -0.10f : 0.08f
            },
            NPC.Center);

        int dustCount = openingVolley ? 18 : 10;
        for (int i = 0; i < dustCount; i++)
        {
            Vector2 velocity = Main.rand.NextVector2CircularEdge(1f, 1f) * Main.rand.NextFloat(2f, 5f);
            Dust dust = Dust.NewDustPerfect(
                GetMuzzle(openingVolley, i) + Main.rand.NextVector2Circular(8f, 8f),
                DustID.GoldFlame,
                velocity,
                90,
                default,
                openingVolley ? 1.6f : 1.2f);
            dust.noGravity = true;
        }

        if (openingVolley)
            ScreenShakeSystem.ShakeAt(NPC.Center, 0.7f, 850f);
    }

    private void SpawnEscortFormation()
    {
        if (!IsAuthority)
            return;

        int parentKey = NPC.whoAmI + 1;
        for (int slot = 0; slot < PhaseTwoEscortCount; slot++)
        {
            if (FindOwnedEscort(slot) >= 0)
                continue;

            int type = GetEscortType(slot);
            Vector2 spawnCenter = NPC.Center + RadiantSunFrigateBase.GetFormationOffset(slot).RotatedBy(NPC.rotation * 0.35f);
            int index = NPC.NewNPC(
                NPC.GetSource_FromAI(),
                (int)spawnCenter.X,
                (int)spawnCenter.Y,
                type);
            if (index < 0 || index >= Main.maxNPCs)
                continue;

            NPC escort = Main.npc[index];
            escort.ai[0] = parentKey;
            escort.ai[1] = slot;
            escort.ai[2] = 0f;
            escort.ai[3] = 0f;
            escort.target = NPC.target;
            escort.Center = spawnCenter;
            escort.velocity = NPC.velocity;
            escort.netUpdate = true;
        }

        _escortPhaseSpawned = CountOwnedEscorts();
        NPC.netUpdate = true;
    }

    private int CountOwnedEscorts()
    {
        int parentKey = NPC.whoAmI + 1;
        int count = 0;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active || npc.ai[0] != parentKey || !IsEscortType(npc.type))
                continue;
            count++;
        }

        return Math.Min(count, MaxEscortCount);
    }

    private int FindOwnedEscort(int slot)
    {
        int parentKey = NPC.whoAmI + 1;
        int expectedType = GetEscortType(slot);
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (npc.active && npc.type == expectedType && npc.ai[0] == parentKey && (int)npc.ai[1] == slot)
                return i;
        }

        return -1;
    }

    private void KillOwnedEscorts()
    {
        if (!IsAuthority)
            return;

        int parentKey = NPC.whoAmI + 1;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active || npc.ai[0] != parentKey || !IsEscortType(npc.type))
                continue;

            npc.active = false;
            npc.netUpdate = true;
            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.SyncNPC, number: i);
        }
    }

    private void KillOwnedProjectiles()
    {
        if (!IsAuthority) return;
        int pa = ModContent.ProjectileType<PA>(), pb = ModContent.ProjectileType<PB>();
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile projectile = Main.projectile[i];
            if (projectile.active && (projectile.type == pa || projectile.type == pb)
                && projectile.ai[0] == NPC.whoAmI + 1)
                projectile.Kill();
        }
    }

    public override bool ModifyCollisionData(Rectangle victimHitbox, ref int immunityCooldownSlot,
        ref MultipliableFloat damageMultiplier, ref Rectangle npcHitbox)
    {
        immunityCooldownSlot = ImmunityCooldownID.Bosses;
        npcHitbox = _contactEnabled && ChariotHull.Intersects(_contactStart, NPC.Center, NPC.rotation, victimHitbox)
            ? victimHitbox : Rectangle.Empty;
        return false;
    }

    public override bool? CanCollideWithPlayerMeleeAttack(Player player, Item item, Rectangle meleeAttackHitbox)
        => ChariotHull.Intersects(NPC.Center, NPC.Center, NPC.rotation, meleeAttackHitbox);

    public override bool? CanBeHitByProjectile(Projectile projectile)
    {
        // Preserve custom projectile collision (including beams), rather than assuming its sprite hitbox.
        for (int part = 0; part < ChariotHull.Count; part++)
            if (projectile.Colliding(projectile.Hitbox, ChariotHull.Bounds(NPC.Center, NPC.rotation, part)))
                return null;
        return false;
    }

    private static bool IsEscortType(int type)
        => type == ModContent.NPCType<RadiantSunFrigateA>()
            || type == ModContent.NPCType<RadiantSunFrigateB>()
            || type == ModContent.NPCType<RadiantSunFrigateC>();

    private static int GetEscortType(int slot)
        => slot switch
        {
            0 => ModContent.NPCType<RadiantSunFrigateA>(),
            1 => ModContent.NPCType<RadiantSunFrigateB>(),
            _ => ModContent.NPCType<RadiantSunFrigateC>()
        };
}
