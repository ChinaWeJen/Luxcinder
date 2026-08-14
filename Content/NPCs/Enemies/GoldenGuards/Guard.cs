using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Enemies.GoldenGuards;

public sealed class Guard : ModNPC
{
    private const float PreferredRange = 280f;
    private const float RetreatRange = 180f;
    private const float PursuitRange = 390f;
    private const float MaximumAttackRange = 520f;
    private const float MaximumForwardSpeed = 2.6f;
    private const float MaximumRetreatSpeed = 2.1f;
    private const int AttackWindupTicks = 78;

    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = 5;
    }

    public override void SetDefaults()
    {
        NPC.width = 58;
        NPC.height = 52;
        NPC.lifeMax = 100;
        NPC.damage = 25;
        NPC.defense = 15;
        NPC.HitSound = new SoundStyle("Luxcinder/Assets/Sounds/GoldenGuardSounds/MetalImpact");
        NPC.DeathSound = SoundID.DD2_KoboldExplosion;
        NPC.value = 500f;
        NPC.knockBackResist = 0.5f;
        NPC.aiStyle = -1;
    }

    public override void AI()
    {
        NPC.TargetClosest(faceTarget: false);
        if (!TryGetTarget(out Player player))
        {
            NPC.EncourageDespawn(60);
            NPC.velocity.X *= 0.95f;
            return;
        }

        Vector2 toPlayer = player.Center - NPC.Center;
        float horizontalDistance = Math.Abs(toPlayer.X);
        float distance = toPlayer.Length();
        int playerDirection = toPlayer.X >= 0f ? 1 : -1;
        bool canSeePlayer = Collision.CanHitLine(
            NPC.position,
            NPC.width,
            NPC.height,
            player.position,
            player.width,
            player.height);

        NPC.direction = playerDirection;
        NPC.spriteDirection = -playerDirection;

        float desiredSpeed = 0f;
        if (!canSeePlayer || horizontalDistance > PursuitRange)
            desiredSpeed = playerDirection * MaximumForwardSpeed;
        else if (horizontalDistance < RetreatRange)
            desiredSpeed = -playerDirection * MaximumRetreatSpeed;
        else if (horizontalDistance > PreferredRange)
            desiredSpeed = playerDirection * MaximumForwardSpeed * 0.65f;

        float acceleration = Math.Abs(desiredSpeed) > Math.Abs(NPC.velocity.X) ? 0.10f : 0.16f;
        NPC.velocity.X = MathHelper.Lerp(NPC.velocity.X, desiredSpeed, acceleration);

        if (NPC.collideX && NPC.velocity.Y == 0f)
        {
            NPC.velocity.Y = -6.4f;
            NPC.netUpdate = true;
        }
        else if (player.Center.Y + 48f < NPC.Center.Y && horizontalDistance < 150f && NPC.velocity.Y == 0f)
        {
            NPC.velocity.Y = -5.6f;
        }

        UpdateAttack(player, distance, canSeePlayer);
        UpdateMovementSound();
    }

    private void UpdateAttack(Player player, float distance, bool canSeePlayer)
    {
        if (distance <= MaximumAttackRange && canSeePlayer)
            NPC.ai[1]++;
        else
            NPC.ai[1] = Math.Max(0f, NPC.ai[1] - 2f);

        if (NPC.ai[1] < AttackWindupTicks)
            return;

        NPC.ai[1] = 0f;
        if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            Vector2 velocity = (player.Center - NPC.Center).SafeNormalize(Vector2.UnitX) * 5.4f;
            Projectile.NewProjectile(
                NPC.GetSource_FromAI(),
                NPC.Center,
                velocity,
                ModContent.ProjectileType<Projectiles.GoldenLaser>(),
                18,
                3f,
                Main.myPlayer);
        }

        SoundEngine.PlaySound(SoundID.Item12 with { Volume = 0.7f, Pitch = -0.5f }, NPC.Center);
    }

    private void UpdateMovementSound()
    {
        if (NPC.velocity.Y == 0f && Math.Abs(NPC.velocity.X) > 0.6f)
        {
            NPC.ai[2]++;
            if (NPC.ai[2] >= 24f)
            {
                NPC.ai[2] = 0f;
                SoundEngine.PlaySound(SoundID.Item35 with { Pitch = -0.5f, Volume = 0.65f }, NPC.Center);
            }
        }
        else
        {
            NPC.ai[2] = 0f;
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
        if (NPC.velocity.Y != 0f || Math.Abs(NPC.velocity.X) < 0.25f)
        {
            NPC.frameCounter = 0d;
            NPC.frame.Y = frameHeight * 4;
            return;
        }

        NPC.frameCounter += 0.16d + Math.Min(0.12d, Math.Abs(NPC.velocity.X) * 0.035d);
        NPC.frame.Y = (int)(NPC.frameCounter % 4d) * frameHeight;
    }
}
