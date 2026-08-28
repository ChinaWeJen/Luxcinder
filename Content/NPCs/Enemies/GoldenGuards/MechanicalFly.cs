using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.GameContent.ItemDropRules;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Enemies.GoldenGuards;

public sealed class MechanicalFly : ModNPC
{
    private const int AttackCooldownTicks = 300;
    private const int RisingDurationTicks = 36;
    private const int DiveDurationTicks = 90;
    private const float OrbitRadius = 92f;
    private const float MaximumOrbitSpeed = 4.2f;
    private const float MaximumRiseSpeed = 8.5f;
    private const float DiveSpeed = 11.5f;

    private ref float StateTimer => ref NPC.ai[0];
    private ref float AttackState => ref NPC.ai[1];
    private ref float AttackCooldown => ref NPC.ai[2];
    private ref float DiveOffsetX => ref NPC.ai[3];

    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = 1;
    }

    public override void SetDefaults()
    {
        NPC.width = 24;
        NPC.height = 24;
        NPC.damage = 15;
        NPC.defense = 5;
        NPC.lifeMax = 50;
        NPC.HitSound = new SoundStyle("Luxcinder/Assets/Sounds/Enemies/GoldenGuards/MetalImpact");
        NPC.DeathSound = SoundID.Item14 with { Volume = 0.4f };
        NPC.value = 750f;
        NPC.npcSlots = 0.5f;
        NPC.knockBackResist = 0.3f;
        NPC.aiStyle = -1;
        NPC.noGravity = true;
        NPC.noTileCollide = true;
        NPC.buffImmune[BuffID.Confused] = true;
    }

    public override void OnSpawn(IEntitySource source)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            AttackCooldown = Main.rand.Next(180, 301);
            NPC.netUpdate = true;
        }
    }

    public override void ModifyNPCLoot(NPCLoot npcLoot)
    {
        npcLoot.Add(ItemDropRule.Common(
            ModContent.ItemType<Items.GoldenGuardsItems.NonferrousMetals>(),
            chanceDenominator: 2));
    }

    public override void AI()
    {
        if (!GoldenGuardTargeting.TryGetActivePlayer(NPC, out Player player))
        {
            NPC.EncourageDespawn(60);
            NPC.velocity.Y -= 0.08f;
            return;
        }

        NPC.spriteDirection = player.Center.X > NPC.Center.X ? -1 : 1;
        NPC.rotation = MathHelper.Clamp(NPC.velocity.X * 0.035f, -0.24f, 0.24f);

        if (AttackCooldown > 0f)
            AttackCooldown--;

        switch ((int)AttackState)
        {
            case 0:
                UpdateOrbit(player);
                if (AttackCooldown <= 0f && Main.netMode != NetmodeID.MultiplayerClient)
                    BeginRising();
                break;

            case 1:
                UpdateRising(player);
                break;

            case 2:
                UpdateDive(player);
                break;
        }

        if (Main.rand.NextBool(8))
        {
            Dust dust = Dust.NewDustDirect(NPC.position, NPC.width, NPC.height, DustID.GoldFlame);
            dust.noGravity = true;
            dust.velocity = -NPC.velocity * 0.15f;
            dust.scale = 0.75f;
        }
    }

    private void UpdateOrbit(Player player)
    {
        StateTimer++;
        float angle = StateTimer * 0.025f + NPC.whoAmI * 0.73f;
        Vector2 desiredPosition = player.Center + new Vector2(0f, -96f) +
            new Vector2(OrbitRadius, 34f).RotatedBy(angle);
        MoveToward(desiredPosition, MaximumOrbitSpeed, 0.11f);

        if (NPC.collideX)
            NPC.velocity.X *= -0.65f;
        if (NPC.collideY)
            NPC.velocity.Y *= -0.65f;
    }

    private void BeginRising()
    {
        AttackState = 1f;
        StateTimer = 0f;
        DiveOffsetX = Main.rand.NextFloat(-140f, 140f);
        NPC.netUpdate = true;
        SoundEngine.PlaySound(SoundID.Item56 with { Pitch = 0.3f }, NPC.Center);
    }

    private void UpdateRising(Player player)
    {
        StateTimer++;
        Vector2 desiredPosition = player.Center + new Vector2(DiveOffsetX, -330f);
        MoveToward(desiredPosition, MaximumRiseSpeed, 0.18f);

        if (StateTimer >= RisingDurationTicks || NPC.Center.Y <= player.Center.Y - 300f || NPC.collideY)
        {
            AttackState = 2f;
            StateTimer = 0f;
            NPC.netUpdate = true;
            SoundEngine.PlaySound(SoundID.Item45 with { Volume = 0.8f }, NPC.Center);
        }
    }

    private void UpdateDive(Player player)
    {
        StateTimer++;
        Vector2 target = player.Center + new Vector2(DiveOffsetX * 0.35f, 72f);
        if (StateTimer <= 18f)
        {
            Vector2 desiredVelocity = (target - NPC.Center).SafeNormalize(Vector2.UnitY) * DiveSpeed;
            NPC.velocity = Vector2.Lerp(NPC.velocity, desiredVelocity, 0.24f);
        }

        bool passedTarget = NPC.velocity.Y > 0f && NPC.Center.Y > target.Y + 72f;
        if (NPC.collideX || NPC.collideY || StateTimer >= DiveDurationTicks || passedTarget)
            EndDive();
    }

    private void EndDive()
    {
        if (NPC.collideX || NPC.collideY)
        {
            SoundEngine.PlaySound(SoundID.Item14 with { Volume = 0.45f }, NPC.Center);
            for (int i = 0; i < 6; i++)
            {
                Dust dust = Dust.NewDustDirect(NPC.position, NPC.width, NPC.height, DustID.GoldFlame);
                dust.velocity = Main.rand.NextVector2Circular(3f, 3f);
                dust.scale = 0.9f;
                dust.noGravity = true;
            }
        }

        AttackState = 0f;
        StateTimer = 0f;
        AttackCooldown = AttackCooldownTicks;
        NPC.velocity *= 0.45f;
        NPC.netUpdate = true;
    }

    public override bool CanHitPlayer(Player target, ref int cooldownSlot)
    {
        return AttackState == 2f &&
            StateTimer > 6f &&
            Collision.CanHitLine(NPC.position, NPC.width, NPC.height, target.position, target.width, target.height);
    }

    private void MoveToward(Vector2 target, float maximumSpeed, float inertia)
    {
        Vector2 desiredVelocity = (target - NPC.Center).SafeNormalize(Vector2.Zero) * maximumSpeed;
        NPC.velocity = Vector2.Lerp(NPC.velocity, desiredVelocity, inertia);
        if (NPC.velocity.LengthSquared() > maximumSpeed * maximumSpeed)
            NPC.velocity = NPC.velocity.SafeNormalize(Vector2.Zero) * maximumSpeed;
    }

}
