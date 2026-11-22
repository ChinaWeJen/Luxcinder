using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.AquariusMirus;

/// <summary>
/// Passive floating parts: two pillars on each side of their owning Aquarius Mirus.
/// The outer pair follows an older body position than the inner pair.
/// </summary>
public sealed class FloatingStonePillar : ModNPC
{
    private const float MaxFollowSpeed = 18f;
    private const float TeleportDistance = 1200f;
    private int _missingOwnerTicks;

    public override bool IsLoadingEnabled(Mod mod) => BossContentAvailability.AquariusMirus;

    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = 1;
        NPCID.Sets.NPCBestiaryDrawOffset.Add(Type, new NPCID.Sets.NPCBestiaryDrawModifiers
        {
            Hide = true
        });
    }

    public override void SetDefaults()
    {
        NPC.width = 40;
        NPC.height = 104;
        NPC.aiStyle = -1;
        NPC.lifeMax = 1;
        NPC.damage = 0;
        NPC.knockBackResist = 0f;
        NPC.noGravity = true;
        NPC.noTileCollide = true;
        NPC.lavaImmune = true;
        NPC.dontTakeDamage = true;
        NPC.chaseable = false;
        NPC.dontCountMe = true;
        NPC.npcSlots = 0f;
    }

    internal static Vector2 GetFormationOffset(int slot)
    {
        float side = slot < 2 ? -1f : 1f;
        bool outer = slot % 2 == 1;
        return new Vector2(side * (outer ? 248f : 144f), outer ? 40f : -12f);
    }

    public override void AI()
    {
        int ownerIndex = (int)NPC.ai[0] - 1;
        int slot = (int)NPC.ai[1];
        if ((uint)ownerIndex >= Main.maxNPCs || (uint)slot >= AquariusMirus.PillarCount)
        {
            Despawn(NPC);
            return;
        }

        NPC owner = Main.npc[ownerIndex];
        if (!owner.active || owner.ModNPC is not AquariusMirus boss)
        {
            NPC.velocity = Vector2.Zero;
            // Spawn packets can arrive before the parent's packet on a new client.
            if (Main.netMode != NetmodeID.MultiplayerClient || ++_missingOwnerTicks > 60)
                Despawn(NPC);
            return;
        }

        _missingOwnerTicks = 0;
        NPC.timeLeft = 60;
        NPC.target = owner.target;
        NPC.Opacity = owner.Opacity;

        if (boss.IsIntroducing)
        {
            NPC.velocity = Vector2.Zero;
            NPC.hide = !boss.HasIntroAnchor || boss.IntroTick < AquariusIntroTimeline.LaunchTick(slot);
            if (NPC.hide) return;
            float age = boss.IntroTick - AquariusIntroTimeline.LaunchTick(slot);
            Vector2 targetCenter = owner.Center + GetFormationOffset(slot);
            Vector2 position = AquariusIntroTimeline.PillarPosition(age, slot, boss.IntroOrigin, targetCenter);
            Vector2 previous = AquariusIntroTimeline.PillarPosition(age - 1f, slot, boss.IntroOrigin, targetCenter);
            NPC.Center = position;
            NPC.rotation = MathHelper.Clamp((position.X - previous.X) * 0.025f, -0.28f, 0.28f);
            if (!Main.dedServ && age < AquariusIntroTimeline.PillarFlightTicks && (int)age % 3 == 0)
            {
                Dust dust = Dust.NewDustPerfect(NPC.Center + new Vector2(0f, 30f), DustID.Water,
                    new Vector2(0f, 1.5f), 100, default, 0.9f);
                dust.noGravity = true;
            }
            return;
        }
        NPC.hide = false;
        if (boss.IsSideLaserActive)
        {
            Vector2 previous = NPC.Center;
            NPC.Center = boss.SidePillarPosition(slot);
            NPC.velocity = Vector2.Zero;
            NPC.rotation = Math.Clamp((NPC.Center.X - previous.X) * .012f, -.15f, .15f);
            return;
        }
        if (boss.IsLaserLockActive)
        {
            Vector2 previous = NPC.Center;
            NPC.Center = boss.LockPillarPosition(slot);
            NPC.velocity = Vector2.Zero;
            NPC.rotation = Math.Clamp((NPC.Center.X - previous.X) * .01f, -.12f, .12f);
            return;
        }
        if (boss.IsLaserFenceActive)
        {
            NPC.velocity = Vector2.Zero;
            Vector2 previous = NPC.Center;
            NPC.Center = boss.FenceNodePosition(slot) + new Vector2(0, 44);
            NPC.rotation = Math.Clamp((NPC.Center.X - previous.X) * .012f, -.2f, .2f)
                * (1f - Math.Clamp(boss.FenceRoundTick / (float)LaserFenceRules.MoveTicks(boss.FenceFast), 0, 1));
            return;
        }

        bool outer = slot % 2 == 1;
        int delay = outer ? AquariusMirus.OuterPillarDelay : AquariusMirus.InnerPillarDelay;
        float phase = (boss.PillarHoverTime - delay) * 0.035f + slot * 0.9f;
        Vector2 floatOffset = new(MathF.Sin(phase * 0.7f) * 3f,
            MathF.Sin(phase) * (outer ? 10f : 7f));
        Vector2 target = boss.GetDelayedCenter(delay) + GetFormationOffset(slot) + floatOffset;
        Vector2 displacement = target - NPC.Center;

        if (displacement.LengthSquared() > TeleportDistance * TeleportDistance)
        {
            NPC.Center = target;
            NPC.velocity = Vector2.Zero;
            if (Main.netMode != NetmodeID.MultiplayerClient)
                NPC.netUpdate = true;
        }
        else
        {
            Vector2 desiredVelocity = displacement * (Main.netMode == NetmodeID.SinglePlayer
                ? global::Luxcinder.Functions.AuthoritySkill.AquariusTuning.Current.PillarFollowStrength : 0.16f);
            if (desiredVelocity.LengthSquared() > MaxFollowSpeed * MaxFollowSpeed)
                desiredVelocity = Vector2.Normalize(desiredVelocity) * MaxFollowSpeed;
            NPC.velocity = Vector2.Lerp(NPC.velocity, desiredVelocity, Main.netMode == NetmodeID.SinglePlayer
                ? global::Luxcinder.Functions.AuthoritySkill.AquariusTuning.Current.PillarFollowSmoothing : 0.18f);
        }

        float rotation = MathHelper.Clamp(NPC.velocity.X * 0.009f, -0.14f, 0.14f)
            + MathF.Sin(phase) * 0.025f;
        NPC.rotation = MathHelper.Lerp(NPC.rotation, rotation, 0.08f);
    }

    public override bool CheckActive() => false;

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        int ownerIndex = (int)NPC.ai[0] - 1;
        if ((uint)ownerIndex >= Main.maxNPCs || Main.npc[ownerIndex].ModNPC is not AquariusMirus boss)
            return false;
        if (!boss.IsIntroducing) return true;
        int slot = (int)NPC.ai[1];
        if (!boss.HasIntroAnchor || boss.IntroTick < AquariusIntroTimeline.LaunchTick(slot)) return false;

        Texture2D texture = TextureAssets.Npc[Type].Value;
        Rectangle frame = NPC.frame;
        if (frame.Width == 0 || frame.Height == 0) frame = texture.Bounds;
        float age = boss.IntroTick - AquariusIntroTimeline.LaunchTick(slot);
        if (age < AquariusIntroTimeline.PillarFlightTicks)
        {
            for (int i = 3; i >= 1; i--)
            {
                Vector2 old = AquariusIntroTimeline.PillarPosition(age - i * 2, slot, boss.IntroOrigin,
                    Main.npc[ownerIndex].Center + GetFormationOffset(slot));
                AquariusMirus.DrawEmergingSprite(spriteBatch, texture, frame, old, screenPos,
                    new Color(60, 170, 210, 0) * (0.12f * (4 - i)), NPC.rotation,
                    new Vector2(NPC.scale), boss.IntroOrigin.Y + 12f, SpriteEffects.None);
            }
        }
        AquariusMirus.DrawEmergingSprite(spriteBatch, texture, frame, NPC.Center, screenPos,
            drawColor * NPC.Opacity, NPC.rotation, new Vector2(NPC.scale),
            boss.IntroOrigin.Y + 12f, SpriteEffects.None);
        return false;
    }

    public override bool CanHitPlayer(Player target, ref int cooldownSlot) => false;

    public override bool? DrawHealthBar(byte hbPosition, ref float scale, ref Vector2 position) => false;

    internal static void Despawn(NPC pillar)
    {
        pillar.active = false;
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.SyncNPC, number: pillar.whoAmI);
    }
}
