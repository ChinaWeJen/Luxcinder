using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Enemies.GoldenGuards;

public sealed class HolyRelicDome : ModNPC
{
    private const float HoverHeight = 180f;
    private const float HoverWidth = 140f;
    private const float MaximumSpeed = 5.2f;
    private const float MaximumAttackRange = 560f;
    private const int AttackRateTicks = 110;
    private const int SoundIntervalTicks = 180;

    private ref float HoverTimer => ref NPC.ai[0];
    private ref float AttackCooldown => ref NPC.ai[1];
    private ref float MovementSoundCooldown => ref NPC.ai[2];

    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = 5;
        NPCID.Sets.TrailCacheLength[Type] = 5;
        NPCID.Sets.TrailingMode[Type] = 0;
    }

    public override void SetDefaults()
    {
        NPC.width = 154;
        NPC.height = 96;
        NPC.lifeMax = 220;
        NPC.damage = 24;
        NPC.defense = 18;
        NPC.knockBackResist = 0.1f;
        NPC.HitSound = new SoundStyle("Luxcinder/Assets/Sounds/GoldenGuardSounds/MetalImpact");
        NPC.DeathSound = SoundID.Item14 with { Volume = 0.8f };
        NPC.value = 1000f;
        NPC.noGravity = true;
        NPC.noTileCollide = true;
        NPC.aiStyle = -1;
    }

    public override void AI()
    {
        NPC.TargetClosest(faceTarget: false);
        if (!TryGetTarget(out Player player))
        {
            NPC.EncourageDespawn(60);
            NPC.velocity.Y -= 0.06f;
            return;
        }

        HoverTimer++;
        if (AttackCooldown > 0f)
            AttackCooldown--;
        if (MovementSoundCooldown > 0f)
            MovementSoundCooldown--;

        float phase = HoverTimer * 0.018f + NPC.whoAmI * 0.61f;
        Vector2 targetPosition = player.Center + new Vector2(
            MathF.Sin(phase) * HoverWidth,
            -HoverHeight + MathF.Sin(phase * 0.63f) * 34f);
        MoveToward(targetPosition);

        Vector2 toPlayer = player.Center - NPC.Center;
        bool canSeePlayer = Collision.CanHitLine(
            NPC.position,
            NPC.width,
            NPC.height,
            player.position,
            player.width,
            player.height);
        if (AttackCooldown <= 0f && toPlayer.LengthSquared() <= MaximumAttackRange * MaximumAttackRange && canSeePlayer)
        {
            if (Main.netMode != NetmodeID.MultiplayerClient)
                FireVolley(player);

            SoundEngine.PlaySound(SoundID.Item75 with { Volume = 0.7f, Pitch = 0.3f }, NPC.Center);
            AttackCooldown = AttackRateTicks;
            NPC.netUpdate = true;
        }

        if (MovementSoundCooldown <= 0f && NPC.velocity.LengthSquared() > 1f)
        {
            SoundEngine.PlaySound(SoundID.Item43 with { Volume = 0.55f, Pitch = -0.2f }, NPC.Center);
            MovementSoundCooldown = SoundIntervalTicks;
        }

        NPC.spriteDirection = toPlayer.X >= 0f ? -1 : 1;
        NPC.rotation = MathHelper.Clamp(NPC.velocity.X * 0.035f, -0.18f, 0.18f);

        if (Main.rand.NextBool(5))
        {
            Dust dust = Dust.NewDustDirect(
                NPC.position,
                NPC.width,
                NPC.height,
                Main.rand.NextBool() ? DustID.GoldFlame : DustID.GemTopaz,
                Scale: 1.1f);
            dust.noGravity = true;
            dust.velocity = NPC.velocity * 0.35f;
        }
    }

    private void MoveToward(Vector2 targetPosition)
    {
        Vector2 offset = targetPosition - NPC.Center;
        float distance = offset.Length();
        Vector2 desiredVelocity = offset.SafeNormalize(Vector2.Zero) * MathHelper.Clamp(distance / 55f, 0f, MaximumSpeed);
        NPC.velocity = Vector2.Lerp(NPC.velocity, desiredVelocity, 0.09f);
    }

    private void FireVolley(Player player)
    {
        Vector2 direction = (player.Center - NPC.Center).SafeNormalize(Vector2.UnitY);
        for (int i = -1; i <= 1; i++)
        {
            Vector2 velocity = direction.RotatedBy(MathHelper.ToRadians(i * 11f)) * 6.5f;
            Projectile.NewProjectile(
                NPC.GetSource_FromAI(),
                NPC.Center,
                velocity,
                ProjectileID.GoldenShowerHostile,
                12,
                2f,
                Main.myPlayer);
        }

    }

    private bool TryGetTarget(out Player player)
    {
        if (NPC.target >= 0 && NPC.target < Main.maxPlayers)
        {
            player = Main.player[NPC.target];
            if (player.active && !player.dead)
                return true;
        }

        player = null;
        return false;
    }

    public override void FindFrame(int frameHeight)
    {
        NPC.frameCounter = (NPC.frameCounter + 0.16d) % Main.npcFrameCount[Type];
        NPC.frame.Y = (int)NPC.frameCounter * frameHeight;
    }

    public override void HitEffect(NPC.HitInfo hit)
    {
        int dustCount = NPC.life <= 0 ? 28 : 8;
        for (int i = 0; i < dustCount; i++)
        {
            int dustType = Main.rand.NextBool(3) ? DustID.Electric : DustID.GoldFlame;
            Dust dust = Dust.NewDustDirect(NPC.position, NPC.width, NPC.height, dustType);
            dust.noGravity = true;
            dust.velocity = Main.rand.NextVector2Circular(NPC.life <= 0 ? 7f : 3f, NPC.life <= 0 ? 7f : 3f);
            dust.scale = NPC.life <= 0 ? 1.8f : 1.1f;
        }
    }
}
