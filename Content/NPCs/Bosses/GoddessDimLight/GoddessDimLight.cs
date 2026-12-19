using System;
using Luxcinder.Content.NPCs.Core.BossPhysics;
using Luxcinder.Content.NPCs.Bosses.GoddessDimLight.LinkedEntities;
using Luxcinder.Content.Projectiles.Bosses;
using Luxcinder.Content.Items.Mission;
using Luxcinder.Content.Items.BOSS_Booty.GoddessDimLightItem;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.Localization;
using Terraria.GameContent.ItemDropRules;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.GoddessDimLight;

public sealed partial class GoddessDimLight : ModNPC
{
    public override bool IsLoadingEnabled(Mod mod) => BossContentAvailability.GoddessDimLight;

    private const string FrostMoonSlashNameKey = "Mods.Luxcinder.BossSkills.GoddessDimLight.FrostMoonSlash";

    private const float HoverDistanceX = 380f;
    private const float HoverDistanceY = 250f;
    private const float WindupDistanceX = 285f;
    private const float WindupDistanceY = 155f;
    private const int SpawnDuration = 75;
    internal const int FrostMoonSlashWindupDuration = 54;
    internal const int FrostMoonSlashDashDuration = 18;
    private const int RecoverDuration = 72;

    private static readonly BossFlightProfile SpawnFlight = new(
        maxSpeed: 16f,
        acceleration: 0.75f,
        braking: 0.95f,
        turningAcceleration: 1.20f,
        arrivalRadius: 190f,
        targetLeadTicks: 6f,
        lateralGrip: 0.06f);

    private static readonly BossFlightProfile HoverFlight = new(
        maxSpeed: 14f,
        acceleration: 0.48f,
        braking: 0.72f,
        turningAcceleration: 0.90f,
        arrivalRadius: 170f,
        targetLeadTicks: 8f,
        lateralGrip: 0.10f);

    private static readonly BossFlightProfile SlashWindupFlight = new(
        maxSpeed: 18f,
        acceleration: 0.95f,
        braking: 1.10f,
        turningAcceleration: 1.45f,
        arrivalRadius: 120f,
        targetLeadTicks: 3f,
        lateralGrip: 0.16f);

    private static readonly BossFlightProfile SlashRecoveryFlight = new(
        maxSpeed: 12f,
        acceleration: 0.38f,
        braking: 1.05f,
        turningAcceleration: 0.75f,
        arrivalRadius: 220f,
        targetLeadTicks: 5f,
        lateralGrip: 0.08f);

    private static readonly BossHoverProfile SacredHover = new(
        horizontalAmplitude: 22f,
        verticalAmplitude: 26f,
        horizontalFrequency: 0.035f,
        verticalFrequency: 0.048f,
        secondaryMotionStrength: 0.42f);

    private enum AttackState : byte
    {
        Spawn,
        Hover,
        FrostMoonSlashWindup,
        FrostMoonSlashDash,
        FrostMoonSlashRecover,
        Retreat,
    }

    private AttackState State => (AttackState)(byte)NPC.ai[0];
    private ref float StateTimer => ref NPC.ai[1];
    private ref float HoverSide => ref NPC.ai[2];
    private ref float LockedSlashAngle => ref NPC.ai[3];
    private bool IsAuthority => Main.netMode != NetmodeID.MultiplayerClient;

    internal bool IsFrostMoonSlashWindup => State == AttackState.FrostMoonSlashWindup;
    internal bool IsFrostMoonSlashDash => State == AttackState.FrostMoonSlashDash;
    internal bool IsFrostMoonSlashRecover => State == AttackState.FrostMoonSlashRecover;
    internal float CurrentStateTimer => StateTimer;

    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[NPC.type] = 1;
    }

    public override void SetDefaults()
    {
        NPC.width = 80;
        NPC.height = 80;
        NPC.damage = 50;
        NPC.defense = 20;
        NPC.lifeMax = 5000;
        NPC.HitSound = SoundID.NPCHit1;
        NPC.DeathSound = SoundID.NPCDeath1;
        NPC.value = 10000f;
        NPC.knockBackResist = 0f;
        NPC.aiStyle = -1;
        NPC.boss = true;
        NPC.noGravity = true;
        NPC.noTileCollide = true;
    }

    public override void ModifyNPCLoot(NPCLoot npcLoot)
    {
        npcLoot.Add(ItemDropRule.Common(ModContent.ItemType<FrozenTear>()));
        npcLoot.Add(ItemDropRule.MasterModeDropOnAllPlayers(ModContent.ItemType<GoddessDimLightTreasureChest>(), 1));
    }

    public override void OnKill()
    {
        global::Luxcinder.LuxcinderWorld.downedGoddessDimLight = true;
    }

    public override void AI()
    {
        PrepareMotion();
        if (!TryGetTarget(out Player target))
        {
            NPC.velocity = motion.UpdateVelocity(NPC.velocity, new Vector2(0f, -10f), 0.06f, 0.5f, 0.10f);
            NPC.EncourageDespawn(10);
            UpdateBodyPose();
            return;
        }

        UpdateEncounter(target);
        FaceTarget(target);
        PlayStateTransitionEffects();

        switch (State)
        {
            case AttackState.Spawn:
                RunSpawn(target);
                break;

            case AttackState.Hover:
                RunHover(target);
                break;

            case AttackState.FrostMoonSlashWindup:
                RunFrostMoonSlashWindup(target);
                break;

            case AttackState.FrostMoonSlashDash:
                RunFrostMoonSlashDash();
                break;

            case AttackState.FrostMoonSlashRecover:
                RunFrostMoonSlashRecover(target);
                break;

            case AttackState.Retreat:
                RunRetreat(target);
                break;
        }

        UpdateBodyPose();
    }

    public override bool CanHitPlayer(Player target, ref int cooldownSlot)
    {
        return State == AttackState.FrostMoonSlashDash;
    }

    private void RunSpawn(Player target)
    {
        if (HoverSide == 0f && IsAuthority)
        {
            HoverSide = Main.rand.NextBool() ? -1f : 1f;
            NPC.netUpdate = true;
        }

        HoverWithProfile(target, SpawnFlight);

        if (AdvanceTimer() >= SpawnDuration)
            SetState(AttackState.Hover);
    }

    private void RunHover(Player target)
    {
        HoverWithProfile(target, HoverFlight);

        if (AdvanceTimer() >= GetHoverDuration() && !ShouldYieldHoverToWorm())
            BeginFrostMoonSlash(target);
    }

    private void RunFrostMoonSlashWindup(Player target)
    {
        Vector2 windupPosition = target.Center + new Vector2(HoverSide * WindupDistanceX, -WindupDistanceY);
        MoveWithProfile(windupPosition, target.velocity, SlashWindupFlight);

        if (AdvanceTimer() >= FrostMoonSlashWindupDuration)
            SetState(AttackState.FrostMoonSlashDash);
    }

    private void RunFrostMoonSlashDash()
    {
        Vector2 dashDirection = LockedSlashAngle.ToRotationVector2();
        float dashSpeed = GetDashSpeed();
        if (StateTimer == 0f)
        {
            BossMotion.LaunchDash(
                NPC,
                dashDirection,
                dashSpeed,
                inheritedVelocityRatio: 0.18f,
                maximumSpeedRatio: 1.08f);
            motion.Reset();

            if (IsAuthority)
                NPC.netUpdate = true;
        }
        else
        {
            NPC.velocity = motion.UpdateVelocity(NPC.velocity, dashDirection * dashSpeed,
                0.24f, 1.65f, 0.26f) * 0.998f;
        }

        if (AdvanceTimer() >= FrostMoonSlashDashDuration)
            SetState(AttackState.FrostMoonSlashRecover);
    }

    private void RunFrostMoonSlashRecover(Player target)
    {
        HoverWithProfile(target, SlashRecoveryFlight);

        if (AdvanceTimer() < RecoverDuration)
            return;

        if (IsAuthority)
            HoverSide = Main.rand.NextBool() ? -1f : 1f;

        SetState(AttackState.Hover);
    }

    private void BeginFrostMoonSlash(Player target)
    {
        if (IsAuthority)
        {
            Vector2 slashDirection = BossMotion.GetInterceptDirection(
                NPC.Center,
                target.Center,
                target.velocity,
                GetDashSpeed(),
                maximumLeadTicks: 14f);
            LockedSlashAngle = slashDirection.ToRotation();
            slashSpriteDirection = slashDirection.X >= 0f ? -1 : 1;
            NPC.spriteDirection = slashSpriteDirection;
        }

        SetState(AttackState.FrostMoonSlashWindup);
    }

    private void SetState(AttackState nextState)
    {
        if (!IsAuthority)
            return;

        NPC.ai[0] = (float)nextState;
        StateTimer = 0f;

        if (nextState == AttackState.FrostMoonSlashWindup)
        {
            Projectile.NewProjectile(
                NPC.GetSource_FromAI(),
                NPC.Center,
                Vector2.Zero,
                ModContent.ProjectileType<GoddessDimLightAttack>(),
                NPC.damage,
                0f,
                Main.myPlayer,
                NPC.whoAmI);
        }

        NPC.netUpdate = true;
    }

    private bool TryGetTarget(out Player target)
    {
        if (IsAuthority && (!NPC.HasValidTarget || Main.player[NPC.target].dead))
        {
            int previousTarget = NPC.target;
            NPC.TargetClosest(false);
            if (NPC.target != previousTarget)
                NPC.netUpdate = true;
        }

        target = NPC.HasValidTarget ? Main.player[NPC.target] : null;
        return target != null && target.active && !target.dead;
    }

    private void FaceTarget(Player target)
    {
        bool committedSwing = IsFrostMoonSlashWindup || IsFrostMoonSlashDash
            || (IsFrostMoonSlashRecover && StateTimer < 24f);
        NPC.spriteDirection = committedSwing && slashSpriteDirection != 0
            ? slashSpriteDirection
            : target.Center.X > NPC.Center.X ? -1 : 1;
    }

    private void HoverWithProfile(Player target, in BossFlightProfile profile)
    {
        Vector2 anchorPosition = target.Center + new Vector2(HoverSide * HoverDistanceX, -HoverDistanceY);
        Vector2 hover = BossMotion.GetHoverOffset(hoverClock, NPC.whoAmI, SacredHover);
        MoveWithProfile(anchorPosition + hover, target.velocity, profile);
    }

    private void MoveWithProfile(Vector2 destination, Vector2 targetVelocity, in BossFlightProfile profile)
    {
        MoveSmoothly(destination, targetVelocity, profile);
    }

    private float AdvanceTimer()
    {
        StateTimer++;
        return StateTimer;
    }

    private int GetHoverDuration()
    {
        float lifeRatio = NPC.life / (float)NPC.lifeMax;
        if (lifeRatio <= 0.25f)
            return 84;
        if (lifeRatio <= 0.50f)
            return 108;
        if (lifeRatio <= 0.75f)
            return 132;
        return 156;
    }

    private float GetDashSpeed()
    {
        float lifeRatio = NPC.life / (float)NPC.lifeMax;
        return lifeRatio <= 0.25f ? 42f : lifeRatio <= 0.50f ? 38f : lifeRatio <= 0.75f ? 34f : 30f;
    }

    private void PlayStateTransitionEffects()
    {
        int currentState = (int)State;
        if ((int)NPC.localAI[0] == currentState)
            return;

        NPC.localAI[0] = currentState;
        if (Main.dedServ || State != AttackState.FrostMoonSlashWindup)
            return;

        CombatText.NewText(NPC.Hitbox, new Color(149, 221, 255), Language.GetTextValue(FrostMoonSlashNameKey), true);
        SoundEngine.PlaySound(SoundID.Item30 with { Pitch = -0.20f, Volume = 0.90f }, NPC.Center);
        for (int i = 0; i < 18; i++)
        {
            Vector2 velocity = Vector2.UnitX.RotatedBy(MathHelper.TwoPi * i / 18f) * Main.rand.NextFloat(1.5f, 4.5f);
            Dust dust = Dust.NewDustPerfect(NPC.Center, DustID.IceTorch, velocity, 80, new Color(155, 226, 255), 1.45f);
            dust.noGravity = true;
        }
    }
}
