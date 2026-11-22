using System;
using Luxcinder.Functions.AuthoritySkill;
using Luxcinder.Content.NPCs.Core.BossPhysics;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.AquariusMirus;

/// <summary>
/// Water elemental boss with delayed floating pillars and a randomized light-path ritual.
/// </summary>
public sealed partial class AquariusMirus : ModNPC
{
    private static readonly BossFluidProfile Fluid = new(
        gravity: 0.105f, buoyancy: 0.145f, airDrag: 0.018f, fluidDrag: 0.075f,
        springStrength: 0.035f, springDamping: 0.32f, maxSpeed: 24f);


    public override bool IsLoadingEnabled(Mod mod) => BossContentAvailability.AquariusMirus;

    public override void SetStaticDefaults() => Main.npcFrameCount[NPC.type] = 1;

    public override void SetDefaults()
    {
        // Eye of Cthulhu's unscaled defaults. CloneDefaults also applies secret-seed
        // adjustments, which would be applied a second time to this NPC.
        NPC.lifeMax = 2800;
        NPC.damage = 15;
        NPC.defense = 12;
        NPC.width = 92;
        NPC.height = 92;
        NPC.knockBackResist = 0f;
        NPC.value = Item.buyPrice(silver: 80);
        NPC.HitSound = SoundID.NPCHit1;
        NPC.DeathSound = SoundID.NPCDeath1;
        NPC.boss = true;
        NPC.aiStyle = -1;
        NPC.noGravity = true;
        NPC.noTileCollide = false;
    }

    public override void ApplyDifficultyAndPlayerScaling(int numPlayers, float balance, float bossAdjustment)
    {
        // Vanilla Eye of Cthulhu's boss-specific adjustment, after the shared difficulty scaling.
        NPC.lifeMax = (int)(NPC.lifeMax * 0.65d * balance * bossAdjustment);
    }

    public override void AI()
    {
        UpdateHitDialogue();
        if (!TryGetTarget(out Player target))
        {
            if (Main.netMode != NetmodeID.MultiplayerClient && NPC.ai[3] != 3f)
            {
                NPC.ai[3] = 3f;
                _fenceActive = _lockActive = false;
                ClearOwnedPillars();
                ClearOwnedTrident();
                NPC.netUpdate = true;
            }
            NPC.dontTakeDamage = true;
            NPC.damage = 0;
            NPC.noTileCollide = true;
            NPC.velocity.Y -= 0.08f;
            NPC.velocity *= 0.985f;
            NPC.EncourageDespawn(60);
            return;
        }

        // Retreat is terminal; a returning player must not resume a half-finished entrance.
        if (NPC.ai[3] == 3f)
        {
            NPC.velocity.Y -= 0.08f;
            NPC.EncourageDespawn(60);
            return;
        }
        if (UpdateIntro()) return;
        ObserveRitualThresholds();
        if (UpdatePhaseTransition(target)) return;

        UpdatePillarFormation();
        // In enclosed debug spawns, retain phasing until the body reaches open space.
        if (NPC.noTileCollide && !Collision.SolidCollision(NPC.position, NPC.width, NPC.height))
            NPC.noTileCollide = false;
        NPC.dontTakeDamage = false;
        TriggerAuthoritySkill();
        if (AuthoritySkillSystem.IsActiveForNpc(NPC.whoAmI))
        {
            AuthoritySkillSystem.UpdateBossArenaPosition(NPC);
            NPC.dontTakeDamage = true;
            return;
        }
        if (UpdateNormalAttackCycle(target)) return;
        BossFluidPhysics.Integrate(NPC, BlendIntroCombatTarget(GetHoverTarget(target)), Fluid);
        UpdateFacingAndRotation();
    }

    public override bool CanHitPlayer(Player target, ref int cooldownSlot)
        => CanStartAuthoritySkill && LightConnectionSchedule.ContactAllowed(NPC.ai[0])
            && !AuthoritySkillSystem.IsActiveForNpc(NPC.whoAmI)
            && !(FindOwnedTrident()?.IsEmerging ?? false);

    private void TriggerAuthoritySkill()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        LightConnectionSchedule.AdvanceClock(ref NPC.ai[0], AuthoritySkillSystem.IsActiveForNpc(NPC.whoAmI));
        byte threshold = LightConnectionSchedule.NextThreshold(_ritualPending);
        if (threshold == 0 || !CanStartAuthoritySkill || NPC.ai[0] < 30 || AuthoritySkillSystem.IsActive
            || (FindOwnedTrident()?.BlocksNextRitual ?? false)) return;

        float lifeRatio = NPC.life / (float)Math.Max(1, NPC.lifeMax);
        int sequenceLength = _tridentSummoned || lifeRatio <= .5f ? 5 : 4;
        if (AuthoritySkillSystem.StartForBoss(ModContent.GetInstance<Luxcinder>(), NPC.whoAmI, sequenceLength))
        {
            NPC.ai[0] = -1f;
            _ritualConsumed |= threshold;
            _ritualPending &= (byte)~threshold;
            ResetFenceInterval();
            NPC.netUpdate = true;
        }
    }

    private bool TryGetTarget(out Player player)
    {
        if (!NPC.HasValidTarget)
            NPC.TargetClosest(false);

        if (NPC.HasValidTarget && (uint)NPC.target < Main.maxPlayers)
        {
            player = Main.player[NPC.target];
            if (player.active && !player.dead && (IsPhaseTransition || Vector2.DistanceSquared(player.Center, NPC.Center) < 4200f * 4200f))
                return true;
        }

        player = null;
        return false;
    }

    private Vector2 GetHoverTarget(Player target)
    {
        // The damped spring provides a short follow lag without predicting player movement.
        return target.Center + new Vector2(0f, Main.netMode == NetmodeID.SinglePlayer
            ? global::Luxcinder.Functions.AuthoritySkill.AquariusTuning.Current.BossHoverOffsetY : -170f);
    }

    private void UpdateFacingAndRotation()
    {
        if (MathF.Abs(NPC.velocity.X) > 0.08f)
            NPC.direction = NPC.velocity.X > 0f ? 1 : -1;

        float targetRotation = NPC.velocity.X * 0.018f;
        NPC.rotation = MathHelper.WrapAngle(NPC.rotation + MathHelper.WrapAngle(targetRotation - NPC.rotation) * 0.08f);
    }
}
