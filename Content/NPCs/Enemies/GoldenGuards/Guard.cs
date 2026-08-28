using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent.ItemDropRules;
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
    private const int AttackTelegraphTicks = 24;
    private const float LaserSpeed = 8.5f;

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
        NPC.HitSound = new SoundStyle("Luxcinder/Assets/Sounds/Enemies/GoldenGuards/MetalImpact");
        NPC.DeathSound = SoundID.DD2_KoboldExplosion;
        NPC.value = 500f;
        NPC.npcSlots = 1f;
        NPC.knockBackResist = 0.5f;
        NPC.aiStyle = -1;
    }

    public override void ModifyNPCLoot(NPCLoot npcLoot)
    {
        npcLoot.Add(ItemDropRule.Common(
            ModContent.ItemType<Items.GoldenGuardsItems.NonferrousMetals>(),
            chanceDenominator: 1,
            minimumDropped: 1,
            maximumDropped: 2));
    }

    public override void AI()
    {
        if (!GoldenGuardTargeting.TryGetActivePlayer(NPC, out Player player))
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
        {
            UpdateAttackTelegraph();
            return;
        }

        NPC.ai[1] = 0f;
        if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            Vector2 velocity = (player.Center - NPC.Center).SafeNormalize(Vector2.UnitX) * LaserSpeed;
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

    private void UpdateAttackTelegraph()
    {
        float telegraphStart = AttackWindupTicks - AttackTelegraphTicks;
        if (NPC.ai[1] < telegraphStart)
            return;

        if (NPC.ai[1] == telegraphStart)
            SoundEngine.PlaySound(SoundID.Item15 with { Volume = 0.45f, Pitch = 0.35f }, NPC.Center);

        if ((int)NPC.ai[1] % 4 == 0)
        {
            Dust dust = Dust.NewDustDirect(NPC.Center - new Vector2(4f), 8, 8, DustID.GoldFlame);
            dust.noGravity = true;
            dust.velocity = Main.rand.NextVector2Circular(1.2f, 1.2f);
            dust.scale = 0.75f;
        }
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

    public override void HitEffect(NPC.HitInfo hit)
    {
        if (NPC.life > 0 || Main.netMode == NetmodeID.Server)
            return;

        SpawnDeathFragment<GuardDeathFragment1>();
        SpawnDeathFragment<GuardDeathFragment2>();
        SpawnDeathFragment<GuardDeathFragment3>();
        SpawnDeathFragment<GuardDeathFragment4>();
        SpawnDeathFragment<GuardDeathFragment5>();
    }

    private void SpawnDeathFragment<T>() where T : ModGore
    {
        Vector2 velocity = Main.rand.NextVector2Circular(3.5f, 3.5f) + new Vector2(0f, Main.rand.NextFloat(-2.5f, -0.8f));
        int goreIndex = Gore.NewGore(
            NPC.GetSource_Death(),
            NPC.position + new Vector2(Main.rand.NextFloat(NPC.width), Main.rand.NextFloat(NPC.height)),
            velocity,
            ModContent.GoreType<T>());

        if (goreIndex >= 0 && goreIndex < Main.maxGore)
            Main.gore[goreIndex].timeLeft = Main.rand.Next(120, 181);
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
