using System;
using Luxcinder.Content.Effects;
using Luxcinder.Content.NPCs.Core.BossPhysics;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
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
    private const int RamWindupDuration = 58;
    private const int RamLockTick = 30;
    private const int RamDuration = 70;
    private const int PhaseTwoEscortCount = 3;
    private const int MaxEscortCount = 3;

    private const float LogicalWidth = 820f;
    private const float LogicalHeight = 400f;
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
        targetLeadTicks: 6f);

    private static readonly BossFlightProfile ArrivalSettleFlight = new(
        maxSpeed: 12f,
        acceleration: 0.40f,
        braking: 1.10f,
        turningAcceleration: 0.85f,
        arrivalRadius: 100f,
        targetLeadTicks: 2f);

    private static readonly BossFlightProfile HoverFlight = new(
        maxSpeed: 9f,
        acceleration: 0.28f,
        braking: 0.45f,
        turningAcceleration: 0.58f,
        arrivalRadius: 220f,
        targetLeadTicks: 7f);

    private static readonly BossFlightProfile WindupFlight = new(
        maxSpeed: 7f,
        acceleration: 0.20f,
        braking: 0.58f,
        turningAcceleration: 0.42f,
        arrivalRadius: 140f,
        targetLeadTicks: 3f);

    private static readonly BossHoverProfile HoverMotion = new(
        horizontalAmplitude: 72f,
        verticalAmplitude: 34f,
        horizontalFrequency: 0.022f,
        verticalFrequency: 0.031f,
        secondaryMotionStrength: 0.38f);

    private readonly ChariotFlight _flight = new();
    private float _motionClock;
    private bool _ramLocked;
    private Vector2 _ramAimPoint;
    private Vector2 _contactStart;
    private bool _contactEnabled;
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

    internal bool EscortsMayAttack => State == ChariotState.Hover || State == ChariotState.BarrageWindup || State == ChariotState.Barrage;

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

        _contactStart = NPC.Center;
        _motionClock++;
        // A joining client may first see any combat state, without running the arrival transition.
        if (State != ChariotState.Arrival)
        {
            NPC.alpha = 0;
            NPC.dontTakeDamage = false;
        }
        NPC.damage = NPC.defDamage;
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

        _flight.UpdateAttitude(NPC);
        _contactEnabled = State == ChariotState.Ram && StateTimer >= 8f && NPC.velocity.LengthSquared() >= 18f * 18f;
        if (IsAuthority && (int)_motionClock % 90 == 0) NPC.netUpdate = true;
        if (Main.netMode != NetmodeID.Server) UpdatePresentation();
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
            _flight.Arrive(NPC, destination, target.velocity, ArrivalFlight);
        else
            _flight.Arrive(NPC, destination, target.velocity, ArrivalSettleFlight);

        float t = MathHelper.Clamp(StateTimer / ArrivalDuration, 0f, 1f);
        NPC.alpha = (int)MathHelper.Clamp(255f * (1f - EaseOutCubic(MathHelper.Clamp(t * 1.25f, 0f, 1f))), 0f, 255f);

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
        anchor += BossMotion.GetHoverOffset(_motionClock, NPC.whoAmI, HoverMotion);
        _flight.Arrive(NPC, anchor, target.velocity, HoverFlight);

        if (IsAuthority)
        {
            if (_phase >= 2 && _escortPhaseSpawned < PhaseTwoEscortCount && (int)StateTimer % 60 == 0)
                SpawnEscortFormation();

            int attackInterval = _phase >= 3 ? 118 : _phase == 2 ? 158 : 206;
            if (AttackTimer >= attackInterval)
            {
                AttackTimer = 0f;
                int pattern = (int)PatternCounter++;
                bool ram = _phase >= 2 && pattern % (_phase >= 3 ? 3 : 2) == 1;
                _ramLocked = false;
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
        _flight.Arrive(NPC, anchor, target.velocity, WindupFlight);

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
        _flight.Arrive(NPC, anchor, target.velocity, WindupFlight);

        bool volleyTick = StateTimer == 1f || StateTimer == 19f || (_phase >= 3 && StateTimer == 37f);
        if (volleyTick)
        {
            if (IsAuthority)
                FireSolarVolley(target, StateTimer == 1f);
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
        Vector2 anchor = target.Center + new Vector2(_hoverSide * 620f, -220f);
        if (!_ramLocked)
            _flight.Arrive(NPC, anchor, target.velocity, WindupFlight);
        else
            _flight.Drive(NPC, Vector2.Zero, 0.8f);

        if (!_ramLocked && StateTimer >= RamLockTick && IsAuthority)
        {
            Vector2 direction = BossMotion.GetInterceptDirection(NPC.Center, target.Center,
                target.velocity, GetRamSpeed(), maximumLeadTicks: 12f);
            _ramDirectionX = direction.X;
            _ramDirectionY = direction.Y;
            float distance = Math.Clamp(Vector2.Distance(NPC.Center, target.Center) + 350f, 650f, 1500f);
            _ramAimPoint = NPC.Center + direction * distance;
            _ramLocked = true;
            NPC.netUpdate = true;
        }

        if (Main.netMode != NetmodeID.Server && StateTimer % 5f == 0f)
            SpawnChargeDust(0.85f);

        if (StateTimer >= RamWindupDuration && _ramLocked && IsAuthority)
        {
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
        _flight.Drive(NPC, direction * GetRamSpeed(), 1.2f);

        if (Main.netMode != NetmodeID.Server && StateTimer % 3f == 0f)
            SpawnRamTrail();

        bool passedEnd = StateTimer >= 16f && Vector2.Dot(_ramAimPoint - NPC.Center, direction) < 0f;
        if ((passedEnd || StateTimer >= RamDuration) && IsAuthority)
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
        _flight.Arrive(NPC, anchor, target.velocity, ArrivalSettleFlight);

        if (StateTimer >= RecoverDuration && IsAuthority)
        {
            if ((int)PatternCounter % 2 == 0) _hoverSide *= -1f;
            State = ChariotState.Hover;
            StateTimer = 0f;
            AttackTimer = 0f;
            NPC.netUpdate = true;
        }
    }

    private void UpdatePhase()
    {
        if (!IsAuthority || State == ChariotState.Arrival || NPC.lifeMax <= 0)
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
        _contactEnabled = false;
        _flight.Drive(NPC, new Vector2(0f, -6f), 0.4f);
        _flight.UpdateAttitude(NPC);
        if (IsAuthority)
        {
            KillOwnedEscorts();
            KillOwnedProjectiles();
            NPC.EncourageDespawn(30);
        }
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

    public override void FindFrame(int frameHeight)
    {
        NPC.frame.Y = 0;
    }

    public override bool CanHitPlayer(Player target, ref int cooldownSlot)
    {
        cooldownSlot = ImmunityCooldownID.Bosses;
        return _contactEnabled;
    }

    public override void OnKill()
    {
        if (!IsAuthority)
            return;

        global::Luxcinder.LuxcinderWorld.downedSolarChariot = true;
        KillOwnedEscorts();
        KillOwnedProjectiles();
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.WorldData);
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
        Vector2 position = NPC.Center + Main.rand.NextVector2Circular(220f, 65f);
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
