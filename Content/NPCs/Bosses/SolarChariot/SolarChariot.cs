using System;
using Luxcinder.Content.Effects;
using Luxcinder.Content.NPCs.Core.BossPhysics;
using Luxcinder.Content.NPCs.Bosses.SolarChariot.LinkedEntities;
using Luxcinder.Content.Projectiles.Bosses.SolarChariot;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.SolarChariot;

/// <summary>
/// Large late-game flying boss. Movement is deliberately deterministic: the
/// authority chooses states and attacks, while clients only simulate the same
/// bounded motion and render the presentation.
/// </summary>
public sealed partial class SolarChariot : ModNPC
{
    public override bool IsLoadingEnabled(Mod mod) => BossContentAvailability.SolarChariot;

    private enum ChariotState : byte
    {
        Arrival,
        Hover,
        BarrageWindup,
        Barrage,
        RamWindup,
        Ram,
        Recover
    }

    private const int ArrivalDuration = 138;
    private const int ArrivalImpactTick = 92;
    private const int BarrageWindupDuration = 42;
    private const int BarrageDuration = 54;
    private const int RecoverDuration = 46;
    private const int RamWindupDuration = 34;
    private const int RamDuration = 52;
    private const int PhaseTwoEscortCount = 3;
    private const int MaxEscortCount = 3;

    private const float LogicalWidth = 560f;
    private const float LogicalHeight = 170f;
    private const float HoverHeight = 300f;
    private const float HoverRadiusPhaseOne = 560f;
    private const float HoverRadiusPhaseTwo = 500f;
    private const float HoverRadiusPhaseThree = 430f;

    private static readonly BossFlightProfile ArrivalFlight = new(
        maxSpeed: 27f,
        acceleration: 0.90f,
        braking: 1.20f,
        turningAcceleration: 1.40f,
        arrivalRadius: 260f,
        targetLeadTicks: 6f,
        lateralGrip: 0.05f);

    private static readonly BossFlightProfile ArrivalSettleFlight = new(
        maxSpeed: 12f,
        acceleration: 0.40f,
        braking: 1.10f,
        turningAcceleration: 0.85f,
        arrivalRadius: 100f,
        targetLeadTicks: 2f,
        lateralGrip: 0.12f);

    private static readonly BossFlightProfile HoverFlight = new(
        maxSpeed: 9f,
        acceleration: 0.28f,
        braking: 0.45f,
        turningAcceleration: 0.58f,
        arrivalRadius: 220f,
        targetLeadTicks: 7f,
        lateralGrip: 0.09f);

    private static readonly BossFlightProfile WindupFlight = new(
        maxSpeed: 7f,
        acceleration: 0.20f,
        braking: 0.58f,
        turningAcceleration: 0.42f,
        arrivalRadius: 140f,
        targetLeadTicks: 3f,
        lateralGrip: 0.14f);

    private static readonly BossHoverProfile HoverMotion = new(
        horizontalAmplitude: 72f,
        verticalAmplitude: 34f,
        horizontalFrequency: 0.022f,
        verticalFrequency: 0.031f,
        secondaryMotionStrength: 0.38f);

    private static readonly BossFlightProfile RamFlight = new(
        maxSpeed: 28f,
        acceleration: 1.20f,
        braking: 0.40f,
        turningAcceleration: 1.05f,
        arrivalRadius: 80f,
        targetLeadTicks: 0f,
        lateralGrip: 0.02f);

    private bool _initialized;
    private bool _arrivalImpactPlayed;
    private float _introStartX;
    private float _introStartY;
    private float _introTargetX;
    private float _introTargetY;
    private float _approachSide = 1f;
    private float _hoverSide = 1f;
    private float _ramDirectionX;
    private float _ramDirectionY;
    private int _phase = 1;
    private int _escortPhaseSpawned;

    private ChariotState State
    {
        get => (ChariotState)Math.Clamp((int)NPC.ai[0], 0, (int)ChariotState.Recover);
        set => NPC.ai[0] = (float)value;
    }

    private ref float StateTimer => ref NPC.ai[1];
    private ref float AttackTimer => ref NPC.ai[2];
    private ref float PatternCounter => ref NPC.ai[3];

    private bool IsAuthority => Main.netMode != NetmodeID.MultiplayerClient;

    public override string Texture => "Luxcinder/Content/NPCs/Bosses/SolarChariot/SolarChariot";

    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = 1;
        NPCID.Sets.TrailCacheLength[Type] = 16;
        NPCID.Sets.TrailingMode[Type] = 0;
    }

    public override void SetDefaults()
    {
        NPC.width = (int)LogicalWidth;
        NPC.height = (int)LogicalHeight;
        NPC.lifeMax = 14000;
        NPC.damage = 100;
        NPC.defDamage = 100;
        NPC.defense = 64;
        NPC.HitSound = SoundID.NPCHit4;
        NPC.DeathSound = SoundID.NPCDeath14;
        NPC.value = Item.buyPrice(0, 20, 0, 0);
        NPC.knockBackResist = 0f;
        NPC.noGravity = true;
        NPC.noTileCollide = true;
        NPC.boss = true;
        NPC.aiStyle = -1;
        NPC.netAlways = true;
        NPC.alpha = 255;
        Music = MusicLoader.GetMusicSlot(Mod, "Assets/Music/Boss/SolarChariot/TheMelodyOfTheBlazingSun");
    }

    public override void ApplyDifficultyAndPlayerScaling(int numPlayers, float balance, float bossAdjustment)
    {
        int baseLife;
        int baseDamage;
        int baseDefense;
        if (Main.masterMode)
        {
            baseLife = 30000;
            baseDamage = 180;
            baseDefense = 86;
        }
        else if (Main.expertMode)
        {
            baseLife = 22000;
            baseDamage = 135;
            baseDefense = 74;
        }
        else
        {
            baseLife = 14000;
            baseDamage = 100;
            baseDefense = 64;
        }

        float playerMultiplier = 1f + MathHelper.Clamp(numPlayers - 1, 0, 7) * 0.16f;
        NPC.lifeMax = (int)MathF.Round(baseLife * playerMultiplier);
        NPC.defDamage = baseDamage;
        NPC.damage = baseDamage;
        NPC.defense = baseDefense;
    }

    private void InitializeArrival()
    {
        if (_initialized)
            return;

        if (IsAuthority)
            NPC.TargetClosest(false);

        State = ChariotState.Arrival;
        StateTimer = 0f;
        AttackTimer = 0f;
        PatternCounter = 0f;
        NPC.alpha = 255;
        NPC.dontTakeDamage = true;
        NPC.damage = 0;
        NPC.noTileCollide = true;
        NPC.velocity = Vector2.Zero;

        _approachSide = 1f;
        _hoverSide = 1f;
        _phase = 1;
        _escortPhaseSpawned = 0;
        _arrivalImpactPlayed = false;

        if (!IsAuthority)
        {
            // Extra AI from the authority replaces these placeholders as soon
            // as the spawn packet arrives.
            _introStartX = NPC.Center.X;
            _introStartY = NPC.Center.Y;
            _introTargetX = NPC.Center.X;
            _introTargetY = NPC.Center.Y;
            _initialized = true;
            return;
        }

        if (!TryGetTarget(out Player target))
        {
            _approachSide = Main.rand.NextBool() ? -1f : 1f;
            _introStartX = NPC.Center.X + _approachSide * 1800f;
            _introStartY = NPC.Center.Y - 520f;
            _introTargetX = NPC.Center.X;
            _introTargetY = NPC.Center.Y;
        }
        else
        {
            _approachSide = Main.rand.NextBool() ? -1f : 1f;
            _introStartX = target.Center.X + _approachSide * 2100f;
            _introStartY = target.Center.Y - 500f;
            _introTargetX = target.Center.X + _approachSide * 520f;
            _introTargetY = target.Center.Y - HoverHeight;
        }

        _hoverSide = _approachSide;
        _initialized = true;
        NPC.Center = new Vector2(_introStartX, _introStartY);
        NPC.netUpdate = true;
    }

    public override void OnSpawn(IEntitySource source)
    {
        InitializeArrival();
    }

    public override void AI()
    {
        if (!_initialized)
        {
            InitializeArrival();
            if (!_initialized)
                return;
        }

        if (!TryGetTarget(out Player target))
        {
            HandleNoTarget();
            return;
        }

        UpdatePhase();
        switch (State)
        {
            case ChariotState.Arrival:
                RunArrival(target);
                break;
            case ChariotState.Hover:
                RunHover(target);
                break;
            case ChariotState.BarrageWindup:
                RunBarrageWindup(target);
                break;
            case ChariotState.Barrage:
                RunBarrage(target);
                break;
            case ChariotState.RamWindup:
                RunRamWindup(target);
                break;
            case ChariotState.Ram:
                RunRam(target);
                break;
            case ChariotState.Recover:
                RunRecover(target);
                break;
        }

        NPC.direction = NPC.velocity.X < -0.15f ? -1 : 1;
        NPC.spriteDirection = NPC.direction;
        if (State != ChariotState.Arrival)
            Lighting.AddLight(NPC.Center, 1.15f, 0.58f, 0.10f);
    }

    private void RunArrival(Player target)
    {
        StateTimer++;
        NPC.dontTakeDamage = true;
        NPC.damage = 0;
        NPC.noTileCollide = true;

        Vector2 destination = new(_introTargetX, _introTargetY);
        if (StateTimer < ArrivalDuration * 0.64f)
            BossMotion.Arrive(NPC, destination, target.velocity, ArrivalFlight);
        else
            BossMotion.Arrive(NPC, destination, target.velocity, ArrivalSettleFlight);

        float t = MathHelper.Clamp(StateTimer / ArrivalDuration, 0f, 1f);
        NPC.alpha = (int)MathHelper.Clamp(255f * (1f - EaseOutCubic(MathHelper.Clamp(t * 1.25f, 0f, 1f))), 0f, 255f);
        NPC.rotation = BossMotion.ApproachAngle(NPC.rotation, NPC.velocity.X * 0.012f, 0.12f);

        if (Main.netMode != NetmodeID.Server)
            SpawnArrivalTrail(t);

        if (!_arrivalImpactPlayed && StateTimer >= ArrivalImpactTick)
        {
            _arrivalImpactPlayed = true;
            if (Main.netMode != NetmodeID.Server)
                PlayArrivalImpact();
        }

        if (StateTimer >= ArrivalDuration && IsAuthority)
        {
            State = ChariotState.Hover;
            StateTimer = 0f;
            AttackTimer = 0f;
            NPC.alpha = 0;
            NPC.dontTakeDamage = false;
            NPC.damage = NPC.defDamage;
            NPC.velocity *= 0.25f;
            NPC.netUpdate = true;
        }
    }

    private void RunHover(Player target)
    {
        StateTimer++;
        AttackTimer++;
        NPC.dontTakeDamage = false;
        NPC.damage = NPC.defDamage;
        NPC.noTileCollide = true;

        float radius = _phase >= 3 ? HoverRadiusPhaseThree : _phase == 2 ? HoverRadiusPhaseTwo : HoverRadiusPhaseOne;
        Vector2 anchor = target.Center + new Vector2(_hoverSide * radius, -HoverHeight);
        BossMotion.Hover(NPC, anchor, target.velocity, StateTimer + _phase * 180f, NPC.whoAmI, HoverFlight, HoverMotion);
        BossMotion.UpdateBank(NPC, HoverFlight.MaxSpeed, 0.16f, 0.12f, -1f);

        if (IsAuthority)
        {
            if (_phase >= 2 && _escortPhaseSpawned < PhaseTwoEscortCount && (int)StateTimer % 60 == 0)
                SpawnEscortFormation();

            if (StateTimer % 360f == 0f)
            {
                _hoverSide *= -1f;
                NPC.netUpdate = true;
            }

            int attackInterval = _phase >= 3 ? 118 : _phase == 2 ? 158 : 206;
            if (AttackTimer >= attackInterval)
            {
                AttackTimer = 0f;
                bool ram = _phase >= 2 && ((int)PatternCounter++ % (_phase >= 3 ? 3 : 2) == 1);
                State = ram ? ChariotState.RamWindup : ChariotState.BarrageWindup;
                StateTimer = 0f;
                NPC.netUpdate = true;
            }
        }
    }

    private void RunBarrageWindup(Player target)
    {
        StateTimer++;
        Vector2 anchor = target.Center + new Vector2(_hoverSide * (_phase >= 3 ? 450f : 520f), -HoverHeight);
        BossMotion.Arrive(NPC, anchor, target.velocity, WindupFlight);
        BossMotion.UpdateBank(NPC, WindupFlight.MaxSpeed, 0.11f, 0.10f, -1f);

        if (Main.netMode != NetmodeID.Server && StateTimer % 6f == 0f)
            SpawnChargeDust(0.65f);

        if (StateTimer >= BarrageWindupDuration && IsAuthority)
        {
            State = ChariotState.Barrage;
            StateTimer = 0f;
            NPC.netUpdate = true;
        }
    }

    private void RunBarrage(Player target)
    {
        StateTimer++;
        Vector2 anchor = target.Center + new Vector2(_hoverSide * (_phase >= 3 ? 450f : 520f), -HoverHeight);
        BossMotion.Arrive(NPC, anchor, target.velocity, WindupFlight);
        NPC.rotation = BossMotion.ApproachAngle(NPC.rotation, MathF.Sin(StateTimer * 0.10f) * 0.04f, 0.12f);

        bool volleyTick = StateTimer == 1f || StateTimer == 19f || (_phase >= 3 && StateTimer == 37f);
        if (volleyTick)
        {
            if (IsAuthority)
                FireSolarVolley(target, StateTimer == 1f);
            if (Main.netMode != NetmodeID.Server)
                PlayBarrageShot(StateTimer == 1f);
        }

        if (StateTimer >= BarrageDuration && IsAuthority)
        {
            State = ChariotState.Recover;
            StateTimer = 0f;
            AttackTimer = 0f;
            NPC.netUpdate = true;
        }
    }

    private void RunRamWindup(Player target)
    {
        StateTimer++;
        Vector2 anchor = target.Center + new Vector2(-_hoverSide * 620f, -220f);
        BossMotion.Arrive(NPC, anchor, target.velocity, WindupFlight);
        NPC.rotation = BossMotion.ApproachAngle(NPC.rotation, -_hoverSide * 0.12f, 0.12f);

        if (Main.netMode != NetmodeID.Server && StateTimer % 5f == 0f)
            SpawnChargeDust(0.85f);

        if (StateTimer >= RamWindupDuration && IsAuthority)
        {
            Vector2 direction = BossMotion.GetInterceptDirection(
                NPC.Center,
                target.Center,
                target.velocity,
                RamFlight.MaxSpeed,
                maximumLeadTicks: 16f);
            _ramDirectionX = direction.X;
            _ramDirectionY = direction.Y;
            BossMotion.LaunchDash(NPC, direction, GetRamSpeed(), inheritedVelocityRatio: 0.18f, maximumSpeedRatio: 1.08f);
            State = ChariotState.Ram;
            StateTimer = 0f;
            NPC.netUpdate = true;
        }
    }

    private void RunRam(Player target)
    {
        StateTimer++;
        NPC.noTileCollide = true;
        NPC.damage = (int)MathF.Round(NPC.defDamage * (_phase >= 3 ? 1.45f : 1.25f));
        Vector2 direction = new(_ramDirectionX, _ramDirectionY);
        BossMotion.MaintainDash(NPC, direction, GetRamSpeed(), steeringAcceleration: 0.95f, drag: 0.998f);
        NPC.rotation = BossMotion.ApproachAngle(NPC.rotation, direction.X * 0.16f, 0.16f);

        if (Main.netMode != NetmodeID.Server && StateTimer % 3f == 0f)
            SpawnRamTrail();

        bool passedTarget = Vector2.Dot(target.Center - NPC.Center, direction) < -80f;
        if ((passedTarget || StateTimer >= RamDuration) && IsAuthority)
        {
            State = ChariotState.Recover;
            StateTimer = 0f;
            AttackTimer = 0f;
            NPC.damage = NPC.defDamage;
            NPC.netUpdate = true;
        }
    }

    private void RunRecover(Player target)
    {
        StateTimer++;
        NPC.damage = NPC.defDamage;
        NPC.noTileCollide = true;
        float radius = _phase >= 3 ? HoverRadiusPhaseThree : _phase == 2 ? HoverRadiusPhaseTwo : HoverRadiusPhaseOne;
        Vector2 anchor = target.Center + new Vector2(_hoverSide * radius, -HoverHeight);
        BossMotion.Arrive(NPC, anchor, target.velocity, ArrivalSettleFlight);
        BossMotion.UpdateBank(NPC, ArrivalSettleFlight.MaxSpeed, 0.14f, 0.11f, -1f);

        if (StateTimer >= RecoverDuration && IsAuthority)
        {
            State = ChariotState.Hover;
            StateTimer = 0f;
            AttackTimer = 0f;
            NPC.netUpdate = true;
        }
    }

    private void UpdatePhase()
    {
        if (State == ChariotState.Arrival || NPC.lifeMax <= 0)
            return;

        float ratio = NPC.life / (float)NPC.lifeMax;
        int nextPhase = ratio <= 0.25f ? 3 : ratio <= 0.50f ? 2 : 1;
        if (nextPhase <= _phase)
            return;

        _phase = nextPhase;
        if (IsAuthority)
        {
            if (_phase >= 2 && _escortPhaseSpawned < PhaseTwoEscortCount)
                SpawnEscortFormation();

            AttackTimer = 0f;
            PatternCounter = 0f;
            NPC.netUpdate = true;
        }
    }

    private void HandleNoTarget()
    {
        NPC.dontTakeDamage = true;
        NPC.damage = 0;
        NPC.noTileCollide = true;
        NPC.velocity *= 0.96f;
        NPC.velocity.Y -= 0.08f;
        if (IsAuthority)
            NPC.EncourageDespawn(30);
    }

    private bool TryGetTarget(out Player target)
    {
        target = null!;
        bool invalidTarget = NPC.target < 0 || NPC.target >= Main.maxPlayers;
        if (!invalidTarget)
            invalidTarget = !Main.player[NPC.target].active || Main.player[NPC.target].dead;

        if (invalidTarget && IsAuthority)
        {
            int previousTarget = NPC.target;
            NPC.TargetClosest(false);
            if (NPC.target != previousTarget)
                NPC.netUpdate = true;
        }

        if (NPC.target < 0 || NPC.target >= Main.maxPlayers)
            return false;

        target = Main.player[NPC.target];
        return target.active && !target.dead;
    }

    private float GetRamSpeed()
        => _phase >= 3 ? 30f : _phase == 2 ? 27f : 24f;

    private static float EaseOutCubic(float t)
    {
        t = MathHelper.Clamp(t, 0f, 1f);
        float inv = 1f - t;
        return 1f - inv * inv * inv;
    }

    private static float EaseInOutCubic(float t)
    {
        t = MathHelper.Clamp(t, 0f, 1f);
        return t < 0.5f ? 4f * t * t * t : 1f - MathF.Pow(-2f * t + 2f, 3f) / 2f;
    }

    public override void FindFrame(int frameHeight)
    {
        NPC.frame.Y = 0;
    }

    public override bool CanHitPlayer(Player target, ref int cooldownSlot)
    {
        return State == ChariotState.Hover || State == ChariotState.Ram;
    }

    public override void OnKill()
    {
        if (!IsAuthority)
            return;

        global::Luxcinder.LuxcinderWorld.downedSolarChariot = true;
        KillOwnedEscorts();
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.WorldData);
    }

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        Texture2D texture = TextureAssets.Npc[Type].Value;
        Rectangle frame = texture.Frame(1, 1, 0, 0);
        Vector2 origin = frame.Size() * 0.5f;
        float scale = GetVisualScale();
        float alpha = 1f - NPC.alpha / 255f;
        Color color = drawColor * alpha;
        Vector2 center = NPC.Center - screenPos;

        if (State == ChariotState.Arrival || State == ChariotState.Ram)
        {
            int trailCount = State == ChariotState.Arrival ? 7 : 4;
            for (int i = trailCount; i >= 1; i--)
            {
                Vector2 oldCenter = NPC.oldPos[Math.Min(i, NPC.oldPos.Length - 1)] + NPC.Size * 0.5f - screenPos;
                float trailAlpha = alpha * (1f - i / (float)(trailCount + 1)) * 0.24f;
                Main.EntitySpriteDraw(texture, oldCenter, frame, new Color(255, 160, 42, 0) * trailAlpha, NPC.rotation, origin, scale * (1f - i * 0.015f), SpriteEffects.None, 0);
            }
        }

        Main.EntitySpriteDraw(texture, center, frame, color, NPC.rotation, origin, scale, SpriteEffects.None, 0);
        if (alpha > 0.02f)
            Main.EntitySpriteDraw(texture, center, frame, new Color(255, 180, 50, 0) * (0.10f * alpha), NPC.rotation, origin, scale * 1.015f, SpriteEffects.None, 0);
        return false;
    }

    private float GetVisualScale()
    {
        if (State != ChariotState.Arrival)
            return 1f;

        float t = MathHelper.Clamp(StateTimer / ArrivalDuration, 0f, 1f);
        if (t < 0.58f)
            return MathHelper.Lerp(0.10f, 0.72f, EaseOutCubic(t / 0.58f));
        return MathHelper.Lerp(0.72f, 1f, EaseInOutCubic((t - 0.58f) / 0.42f));
    }

    private void SpawnArrivalTrail(float progress)
    {
        if (StateTimer % 3f != 0f)
            return;

        Vector2 back = NPC.Center - NPC.velocity.SafeNormalize(Vector2.UnitX) * Main.rand.NextFloat(80f, 260f);
        int dustType = Main.rand.NextBool(3) ? DustID.GoldFlame : DustID.Enchanted_Gold;
        Dust dust = Dust.NewDustPerfect(back, dustType, -NPC.velocity * 0.08f, 100, default, MathHelper.Lerp(1.1f, 2.4f, progress));
        dust.noGravity = true;
    }

    private void SpawnChargeDust(float strength)
    {
        Vector2 position = NPC.Center + Main.rand.NextVector2Circular(NPC.width * 0.36f, NPC.height * 0.42f);
        Dust dust = Dust.NewDustPerfect(position, DustID.GoldFlame, Main.rand.NextVector2Circular(1.5f, 1.5f), 120, default, 1.1f + strength);
        dust.noGravity = true;
    }

    private void SpawnRamTrail()
    {
        Vector2 position = NPC.Center - new Vector2(_ramDirectionX, _ramDirectionY) * Main.rand.NextFloat(100f, 320f);
        Dust dust = Dust.NewDustPerfect(position, DustID.GoldFlame, Main.rand.NextVector2Circular(1.8f, 1.8f), 110, default, 1.8f);
        dust.noGravity = true;
    }

    private void PlayArrivalImpact()
    {
        for (int i = 0; i < 36; i++)
        {
            Vector2 velocity = Main.rand.NextVector2CircularEdge(1f, 1f) * Main.rand.NextFloat(2f, 8f);
            Dust dust = Dust.NewDustPerfect(NPC.Center, i % 3 == 0 ? DustID.Enchanted_Gold : DustID.GoldFlame, velocity, 80, default, Main.rand.NextFloat(1.5f, 3.0f));
            dust.noGravity = true;
        }

        SoundEngine.PlaySound(SoundID.Item14 with { Volume = 0.95f, Pitch = -0.20f }, NPC.Center);
        ScreenShakeSystem.ShakeAt(NPC.Center, 4.5f, 1700f);
    }
}
