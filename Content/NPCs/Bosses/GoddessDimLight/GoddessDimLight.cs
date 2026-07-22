using System;
using Luxcinder.Content.Projectiles.Bosses;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.GoddessDimLight;

public sealed class GoddessDimLight : ModNPC
{
    private const string FrostMoonSlashNameKey = "Mods.Luxcinder.BossSkills.GoddessDimLight.FrostMoonSlash";

    private const float HoverDistanceX = 380f;
    private const float HoverDistanceY = 250f;
    private const float WindupDistanceX = 285f;
    private const float WindupDistanceY = 155f;
    private const int SpawnDuration = 75;
    internal const int FrostMoonSlashWindupDuration = 54;
    internal const int FrostMoonSlashDashDuration = 18;
    private const int RecoverDuration = 72;

    private enum AttackState : byte
    {
        Spawn,
        Hover,
        FrostMoonSlashWindup,
        FrostMoonSlashDash,
        FrostMoonSlashRecover,
    }

    private AttackState State => (AttackState)(byte)NPC.ai[0];
    private ref float StateTimer => ref NPC.ai[1];
    private ref float HoverSide => ref NPC.ai[2];
    private ref float LockedSlashAngle => ref NPC.ai[3];
    private bool IsAuthority => Main.netMode != NetmodeID.MultiplayerClient;

    internal bool IsFrostMoonSlashWindup => State == AttackState.FrostMoonSlashWindup;
    internal bool IsFrostMoonSlashDash => State == AttackState.FrostMoonSlashDash;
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

    public override void AI()
    {
        if (!TryGetTarget(out Player target))
        {
            NPC.velocity.Y -= 0.08f;
            NPC.EncourageDespawn(10);
            return;
        }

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
        }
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

        MoveTowards(GetHoverPosition(target), 0.08f, 16f);
        NPC.rotation = MathHelper.Lerp(NPC.rotation, 0f, 0.10f);

        if (AdvanceTimer() >= SpawnDuration)
            SetState(AttackState.Hover);
    }

    private void RunHover(Player target)
    {
        MoveTowards(GetHoverPosition(target), 0.075f, 14f);
        NPC.rotation = MathHelper.Lerp(NPC.rotation, 0f, 0.12f);

        if (AdvanceTimer() >= GetHoverDuration())
            BeginFrostMoonSlash(target);
    }

    private void RunFrostMoonSlashWindup(Player target)
    {
        Vector2 windupPosition = target.Center + new Vector2(HoverSide * WindupDistanceX, -WindupDistanceY);
        MoveTowards(windupPosition, 0.11f, 18f);

        float tilt = -HoverSide * 0.25f;
        NPC.rotation = MathHelper.Lerp(NPC.rotation, tilt, 0.15f);

        if (AdvanceTimer() >= FrostMoonSlashWindupDuration)
            SetState(AttackState.FrostMoonSlashDash);
    }

    private void RunFrostMoonSlashDash()
    {
        Vector2 dashDirection = LockedSlashAngle.ToRotationVector2();
        float dashSpeed = GetDashSpeed();
        NPC.velocity = Vector2.Lerp(NPC.velocity, dashDirection * dashSpeed, 0.52f);
        NPC.rotation = MathHelper.Lerp(NPC.rotation, -HoverSide * 0.16f, 0.24f);

        if (AdvanceTimer() >= FrostMoonSlashDashDuration)
            SetState(AttackState.FrostMoonSlashRecover);
    }

    private void RunFrostMoonSlashRecover(Player target)
    {
        MoveTowards(GetHoverPosition(target), 0.055f, 12f);
        NPC.rotation = MathHelper.Lerp(NPC.rotation, 0f, 0.075f);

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
            Vector2 slashDirection = target.Center - NPC.Center;
            if (slashDirection.LengthSquared() < 0.001f)
                slashDirection = new Vector2(-HoverSide, 0f);

            LockedSlashAngle = slashDirection.ToRotation();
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
                NPC.whoAmI,
                LockedSlashAngle);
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
        NPC.spriteDirection = target.Center.X > NPC.Center.X ? -1 : 1;
    }

    private Vector2 GetHoverPosition(Player target)
    {
        float bob = (float)Math.Sin((Main.GameUpdateCount + NPC.whoAmI * 23) * 0.045f) * 20f;
        return target.Center + new Vector2(HoverSide * HoverDistanceX, -HoverDistanceY + bob);
    }

    private void MoveTowards(Vector2 destination, float acceleration, float maxSpeed)
    {
        Vector2 desiredVelocity = (destination - NPC.Center) * acceleration;
        if (desiredVelocity.LengthSquared() > maxSpeed * maxSpeed)
            desiredVelocity = desiredVelocity.SafeNormalize(Vector2.Zero) * maxSpeed;

        NPC.velocity = Vector2.Lerp(NPC.velocity, desiredVelocity, 0.18f);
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
