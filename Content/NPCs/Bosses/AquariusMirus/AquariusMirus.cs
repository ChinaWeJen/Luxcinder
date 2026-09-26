using System;
using Luxcinder.Functions.AuthoritySkill;
using Luxcinder.Content.NPCs.Core.BossPhysics;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.AquariusMirus;

/// <summary>
/// Early-game water elemental boss. Combat actions are deliberately absent;
/// this class currently establishes its movement and physical body model.
/// </summary>
public sealed class AquariusMirus : ModNPC
{
    private static readonly BossFluidProfile Fluid = new(
        gravity: 0.105f, buoyancy: 0.145f, airDrag: 0.018f, fluidDrag: 0.075f,
        springStrength: 0.0028f, springDamping: 0.055f, maxSpeed: 11f);

    private const float FollowDistanceX = 300f;
    private const float FollowDistanceY = -170f;
    private const float FollowLeadTicks = 12f;

    public override bool IsLoadingEnabled(Mod mod) => BossContentAvailability.AquariusMirus;

    public override void SetStaticDefaults() => Main.npcFrameCount[NPC.type] = 1;

    public override void SetDefaults()
    {
        NPC.width = 92;
        NPC.height = 92;
        NPC.damage = 0;
        NPC.defense = 12;
        NPC.lifeMax = 1800;
        NPC.knockBackResist = 0f;
        NPC.value = Item.buyPrice(silver: 80);
        NPC.HitSound = SoundID.NPCHit1;
        NPC.DeathSound = SoundID.NPCDeath1;
        NPC.boss = true;
        NPC.aiStyle = -1;
        NPC.noGravity = true;
        NPC.noTileCollide = false;
    }

    public override void AI()
    {
        if (!TryGetTarget(out Player target))
        {
            NPC.dontTakeDamage = true;
            NPC.damage = 0;
            NPC.velocity.Y -= 0.08f;
            NPC.velocity *= 0.985f;
            NPC.EncourageDespawn(60);
            return;
        }

        NPC.dontTakeDamage = false;
        TriggerAuthoritySkill();
        if (AuthoritySkillSystem.IsActiveForNpc(NPC.whoAmI))
        {
            NPC.velocity = Vector2.Zero;
            NPC.dontTakeDamage = true;
            return;
        }
        BossFluidPhysics.Integrate(NPC, GetHoverTarget(target), Fluid);
        UpdateFacingAndRotation();
    }

    public override bool CanHitPlayer(Player target, ref int cooldownSlot) => false;

    private void TriggerAuthoritySkill()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        float lifeRatio = NPC.life / (float)Math.Max(1, NPC.lifeMax);
        int triggerMask = (int)NPC.ai[0];
        if (AuthoritySkillSystem.IsActive)
            return;

        int nextTrigger = lifeRatio <= 0.80f && (triggerMask & 1) == 0 ? 1
            : lifeRatio <= 0.50f && (triggerMask & 2) == 0 ? 2
            : lifeRatio <= 0.20f && (triggerMask & 4) == 0 ? 4
            : 0;
        if (nextTrigger == 0 || (triggerMask & nextTrigger) != 0)
            return;

        NPC.ai[0] = triggerMask | nextTrigger;
        NPC.netUpdate = true;
        int sequenceLength = nextTrigger switch
        {
            1 => 4,
            2 => 5,
            _ => 6
        };
        AuthoritySkillSystem.StartForBoss(ModContent.GetInstance<Luxcinder>(), NPC.whoAmI, sequenceLength);
    }

    private bool TryGetTarget(out Player player)
    {
        if (!NPC.HasValidTarget)
            NPC.TargetClosest(false);

        if (NPC.HasValidTarget && (uint)NPC.target < Main.maxPlayers)
        {
            player = Main.player[NPC.target];
            if (player.active && !player.dead && Vector2.DistanceSquared(player.Center, NPC.Center) < 4200f * 4200f)
                return true;
        }

        player = null;
        return false;
    }

    private Vector2 GetHoverTarget(Player target)
    {
        float ticks = (float)Main.GameUpdateCount;
        float side = NPC.whoAmI % 2 == 0 ? 1f : -1f;
        Vector2 anchor = target.Center + new Vector2(side * FollowDistanceX, FollowDistanceY) + target.velocity * FollowLeadTicks;
        float waveX = MathF.Sin(ticks * 0.023f + NPC.whoAmI * 0.71f) * 42f;
        float waveY = MathF.Sin(ticks * 0.041f + NPC.whoAmI * 1.13f) * 30f
            + MathF.Cos(ticks * 0.013f + NPC.whoAmI) * 14f;
        return anchor + new Vector2(waveX, waveY);
    }

    private void UpdateFacingAndRotation()
    {
        if (MathF.Abs(NPC.velocity.X) > 0.08f)
            NPC.direction = NPC.velocity.X > 0f ? 1 : -1;

        float targetRotation = NPC.velocity.X * 0.018f;
        NPC.rotation = MathHelper.WrapAngle(NPC.rotation + MathHelper.WrapAngle(targetRotation - NPC.rotation) * 0.08f);
    }
}
