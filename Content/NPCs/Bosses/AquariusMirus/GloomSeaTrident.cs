using System;
using System.IO;
using Luxcinder.Functions.AuthoritySkill;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.AquariusMirus;

public sealed partial class GloomSeaTrident : ModNPC
{
    // ai[0]: owner + 1, ai[1]: state, ai[2]: state clock, ai[3]: combo used this interval.
    private TridentState State => (TridentState)(int)NPC.ai[1];
    private float Clock => NPC.ai[2];
    private bool IsAuthority => Main.netMode != NetmodeID.MultiplayerClient;
    private bool _initialized;
    private bool _grounded;
    private Vector2 _ground;
    private Vector2 _formation;
    private Vector2 _phaseOrigin;
    private Vector2 _aim = Vector2.UnitY;
    private Vector2 _sweepTarget;
    private float _slamStartRotation;
    private float _slamSide = 1f;
    private int _missingOwnerTicks;
    private Vector2 _fallVelocity;
    private Vector2 _lastCenter;
    internal bool IsRemnant => GloomSeaTridentTimeline.IsRemnant(State);
    internal bool IsEmerging => State == TridentState.Emerging;
    internal bool BlocksNextRitual => GloomSeaTridentTimeline.BlocksRitual(State, Clock, NPC.ai[3] > 0f);

    public override bool IsLoadingEnabled(Mod mod) => BossContentAvailability.AquariusMirus;

    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = 1;
        NPCID.Sets.NPCBestiaryDrawOffset.Add(Type, new NPCID.Sets.NPCBestiaryDrawModifiers { Hide = true });
    }

    public override void SetDefaults()
    {
        NPC.width = 70;
        NPC.height = 290;
        NPC.aiStyle = -1;
        NPC.lifeMax = 1400;
        NPC.damage = 15;
        NPC.defense = 6;
        NPC.knockBackResist = 0f;
        NPC.noGravity = true;
        // Terrain impact is tested at the leading tip, including the path between frames.
        NPC.noTileCollide = true;
        NPC.lavaImmune = true;
        NPC.dontCountMe = true;
        NPC.npcSlots = 0f;
        NPC.dontTakeDamage = true;
        NPC.HitSound = SoundID.NPCHit4;
        NPC.DeathSound = SoundID.NPCDeath14;
        NPC.netAlways = true;
    }

    internal void Initialize(NPC owner, Vector2 ground)
    {
        _ground = ground;
        _formation = owner.Center + GloomSeaTridentTimeline.FormationOffset;
        _phaseOrigin = ground;
        NPC.lifeMax = GloomSeaTridentTimeline.CompanionLife(owner.lifeMax);
        NPC.life = NPC.lifeMax;
        NPC.damage = owner.damage;
        NPC.defDamage = NPC.damage;
        NPC.Center = GloomSeaTridentTimeline.Emergence(0f, ground, _formation);
        _lastCenter = NPC.Center;
        NPC.target = owner.target;
        _initialized = true;
        ChangeState(TridentState.Emerging);
    }

    public override bool CheckActive() => false;

    public override void AI()
    {
        NPC.velocity = Vector2.Zero;
        if (IsRemnant)
        {
            UpdateRemnant();
            UpdateBodyBounds();
            return;
        }
        _fallVelocity = NPC.Center - _lastCenter;
        _lastCenter = NPC.Center;
        NPC.behindTiles = State == TridentState.Embedded && _grounded;
        int ownerIndex = (int)NPC.ai[0] - 1;
        if ((uint)ownerIndex >= Main.maxNPCs) { Retire(); return; }
        NPC owner = Main.npc[ownerIndex];
        if (!owner.active || owner.ModNPC is not AquariusMirus boss)
        {
            // Spawn packets may reach a joining client before its parent's packet.
            if (IsAuthority || ++_missingOwnerTicks > 60) Retire();
            return;
        }
        _missingOwnerTicks = 0;
        if (!boss.CanStartAuthoritySkill && !boss.IsPhaseTransition && !boss.IsLaserFenceActive && !boss.IsLaserLockActive && !boss.IsSideLaserActive) { if (IsAuthority) Retire(); return; }
        NPC.timeLeft = 60;
        NPC.target = owner.target;
        if (!_initialized) return;

        bool ritual = AuthoritySkillSystem.IsActiveForNpc(ownerIndex) || boss.IsPhaseTransition || boss.IsLaserFenceActive || boss.IsLaserLockActive || boss.IsSideLaserActive;
        NPC.dontTakeDamage = State == TridentState.Emerging || ritual;
        NPC.chaseable = !NPC.dontTakeDamage;
        if (State == TridentState.Emerging)
        {
            NPC.Center = GloomSeaTridentTimeline.Emergence(Clock, _ground, _formation);
            NPC.rotation = Clock >= GloomSeaTridentTimeline.BreakEnd
                ? MathF.Sin((Clock - GloomSeaTridentTimeline.BreakEnd) / 66f * MathF.PI) * -.18f : 0f;
            UpdateEmergenceVisuals();
            if (Clock >= GloomSeaTridentTimeline.DeployEnd && IsAuthority) ChangeState(TridentState.Following);
        }
        else if (ritual)
        {
            if (IsAuthority && State != TridentState.Following) ChangeState(TridentState.Following);
            Follow(owner, 20f);
            NPC.ai[2] = 0f;
            NPC.ai[3] = 0f;
            NPC.Opacity = 1f;
        }
        else if (TryGetTarget(owner, out Player player))
        {
            UpdateCombat(owner, player);
        }
        else if (IsAuthority) Retire();

        UpdateBodyBounds();
        UpdateAttackVisuals();
        NPC.ai[2]++;
        if (IsAuthority && (int)Clock % 30 == 0) NPC.netUpdate = true;
    }

    private void UpdateCombat(NPC owner, Player player)
    {
        switch (State)
        {
            case TridentState.Following:
                NPC.Opacity = 1f;
                Follow(owner, 18f);
                if (owner.ModNPC is AquariusMirus boss && !boss.FenceIntervalReserved && boss.CanStartNormalAttack
                    && GloomSeaTridentTimeline.CanBeginCombo(State, Clock, NPC.ai[3] > 0f) && IsAuthority)
                {
                    NPC.ai[3] = 1f;
                    _phaseOrigin = NPC.Center;
                    _aim = (player.Center - NPC.Center).SafeNormalize(Vector2.UnitY);
                    BeginSelectedAttack(owner, player);
                }
                break;
            case TridentState.Charging:
                if (Clock < GloomSeaTridentTimeline.AimLockTick)
                    _aim = (player.Center - NPC.Center).SafeNormalize(Vector2.UnitY);
                NPC.rotation = _aim.ToRotation() + MathHelper.PiOver2;
                float charge = GloomSeaTridentTimeline.Smooth(Clock / GloomSeaTridentTimeline.ChargeTicks);
                NPC.Center = _phaseOrigin - _aim * (38f * charge);
                if (Clock >= GloomSeaTridentTimeline.ChargeTicks && IsAuthority) ChangeState(TridentState.Dashing);
                break;
            case TridentState.Dashing:
                UpdateDash(player);
                break;
            case TridentState.Embedded:
                if (_grounded)
                {
                    NPC.Center = _phaseOrigin + _aim * GloomSeaTridentTimeline.EmbeddedDepth(Clock);
                    if (Clock >= GloomSeaTridentTimeline.EmbeddedHoldEnd && Clock < GloomSeaTridentTimeline.PulloutStart)
                        NPC.Center += new Vector2(-_aim.Y, _aim.X) * MathF.Sin(Clock * 2.4f) * 2.5f;
                }
                else
                {
                    NPC.Opacity = 1f - Math.Clamp(Clock / 20f, 0f, 1f);
                    MoveTowards(owner.Center + GloomSeaTridentTimeline.FormationOffset, 36f, .12f);
                }
                if (Clock >= (_grounded ? GloomSeaTridentTimeline.EmbeddedTicks : GloomSeaTridentTimeline.AirRecallTicks) && IsAuthority)
                {
                    if (_attackChoice == 2) ChangeState(TridentState.Returning);
                    else if (owner.ModNPC is AquariusMirus puzzleBoss && puzzleBoss.HasPrimedTrident)
                    { puzzleBoss.FinishTridentSeal(); ChangeState(TridentState.Returning); }
                    else BeginSweep(owner, player);
                }
                break;
            case TridentState.TideReturn:
                UpdateTideReturn(owner);
                break;
            case TridentState.TripleCast:
                UpdateTripleCast(owner, player);
                break;
            case TridentState.Sweeping:
                NPC.rotation = GloomSeaTridentTimeline.SlamRotation(Clock, _slamStartRotation, _slamSide);
                NPC.Center = GloomSeaTridentTimeline.SlamPosition(Clock, _phaseOrigin, _sweepTarget, _slamStartRotation, _slamSide);
                NPC.Opacity = Math.Clamp((Clock + 1f) / 10f, 0f, 1f);
                if (Clock >= GloomSeaTridentTimeline.SweepTicks && IsAuthority) ChangeState(TridentState.Returning);
                break;
            case TridentState.Returning:
                NPC.Opacity = Math.Min(1f, NPC.Opacity + .06f);
                Follow(owner, 26f);
                if (IsAuthority && (Vector2.DistanceSquared(NPC.Center, owner.Center + GloomSeaTridentTimeline.FormationOffset) < 28f * 28f
                    || Clock >= GloomSeaTridentTimeline.ReturnLimit)) ChangeState(TridentState.Following);
                break;
        }
    }

    private void UpdateDash(Player player)
    {
        int ownerIndex = (int)NPC.ai[0] - 1;
        AquariusMirus boss = (uint)ownerIndex < Main.maxNPCs ? Main.npc[ownerIndex].ModNPC as AquariusMirus : null;
        Vector2 leading = NPC.Center + _aim * GloomSeaTridentTimeline.TipOffset;
        boss?.TryStrikeSeal(leading, leading + _aim * GloomSeaTridentTimeline.DashSpeed);
        NPC.rotation = _aim.ToRotation() + MathHelper.PiOver2;
        Vector2 tip = NPC.Center + _aim * (GloomSeaTridentTimeline.Length * .5f - 8f);
        // Sweep the leading edge in small steps so fast motion cannot skip thin terrain.
        for (float distance = 0f; distance <= GloomSeaTridentTimeline.DashSpeed; distance += 2f)
        {
            Vector2 probe = tip + _aim * distance;
            if (!Collision.SolidCollision(probe - new Vector2(6f), 12, 12)) continue;
            NPC.Center += _aim * distance;
            if (IsAuthority)
            {
                _grounded = true;
                _phaseOrigin = NPC.Center;
                ChangeState(TridentState.Embedded);
                if (_attackChoice == 2) SpawnRiftWaves();
            }
            return;
        }
        NPC.Center += _aim * GloomSeaTridentTimeline.DashSpeed;
        // A server has no camera. Its fallback view covers a standard full-HD viewport.
        float halfWidth = Main.netMode == NetmodeID.Server ? 1100f : Math.Max(800f, Main.screenWidth * .5f + 180f);
        float halfHeight = Main.netMode == NetmodeID.Server ? 720f : Math.Max(550f, Main.screenHeight * .5f + 180f);
        Vector2 relative = NPC.Center - player.Center;
        bool outsideView = Math.Abs(relative.X) > halfWidth || Math.Abs(relative.Y) > halfHeight;
        if (!Main.dedServ && Main.netMode == NetmodeID.SinglePlayer && Main.screenWidth > 0 && Main.screenHeight > 0)
        {
            Vector2 screen = NPC.Center - Main.screenPosition;
            outsideView = screen.X < -160f || screen.Y < -160f
                || screen.X > Main.screenWidth + 160f || screen.Y > Main.screenHeight + 160f;
        }
        bool outsideWorld = NPC.Center.X < 64f || NPC.Center.Y < 64f
            || NPC.Center.X > Main.maxTilesX * 16f - 64f || NPC.Center.Y > Main.maxTilesY * 16f - 64f;
        if (IsAuthority && ((Clock > 10f && outsideView) || outsideWorld || Clock >= GloomSeaTridentTimeline.DashLimit))
        {
            _grounded = false;
            _phaseOrigin = NPC.Center;
            ChangeState(TridentState.Embedded);
        }
    }

    private void BeginSweep(NPC owner, Player player)
    {
        (owner.ModNPC as AquariusMirus)?.FinishTridentSeal();
        if (!_grounded) NPC.Center = owner.Center + GloomSeaTridentTimeline.FormationOffset;
        _phaseOrigin = NPC.Center;
        if (!TryFindSlamGround(player, out _sweepTarget))
        {
            // Airborne players over a deep chasm must not lure the whole combo offscreen.
            ChangeState(TridentState.Returning);
            return;
        }
        _slamStartRotation = MathHelper.WrapAngle(NPC.rotation);
        _slamSide = _sweepTarget.X >= NPC.Center.X ? 1f : -1f;
        ChangeState(TridentState.Sweeping);
    }

    private static bool TryFindSlamGround(Player player, out Vector2 ground)
    {
        float x = Math.Clamp(player.Center.X, 160f, Main.maxTilesX * 16f - 160f);
        int tileX = (int)(x / 16f);
        int startY = Math.Clamp((int)(player.Bottom.Y / 16f), 10, Main.maxTilesY - 11);
        int endY = Math.Min(startY + 32, Main.maxTilesY - 10);
        for (int y = startY; y < endY; y++)
        {
            Tile tile = Main.tile[tileX, y];
            if (WorldGen.SolidOrSlopedTile(tileX, y)
                || tile.HasTile && !tile.IsActuated && Main.tileSolidTop[tile.TileType])
            {
                ground = new Vector2(x, y * 16f);
                return true;
            }
        }
        ground = default;
        return false;
    }

    private void Follow(NPC owner, float maxSpeed)
    {
        MoveTowards(owner.Center + GloomSeaTridentTimeline.FormationOffset, maxSpeed, .1f);
        float angle = MathF.Sin((float)Main.GameUpdateCount * .025f) * .07f;
        NPC.rotation = NPC.rotation.AngleLerp(angle, .12f);
    }

    private void MoveTowards(Vector2 destination, float maxSpeed, float factor)
    {
        Vector2 movement = (destination - NPC.Center) * factor;
        if (movement.LengthSquared() > maxSpeed * maxSpeed) movement = movement.SafeNormalize(Vector2.Zero) * maxSpeed;
        NPC.Center += movement;
    }

    private void ChangeState(TridentState state)
    {
        NPC.ai[1] = (float)state;
        NPC.ai[2] = 0f;
        NPC.netUpdate = true;
    }

    public override bool CheckDead()
    {
        NPC.life = 1;
        NPC.dontTakeDamage = true;
        NPC.chaseable = false;
        NPC.damage = 0;
        if (!IsRemnant && IsAuthority)
        {
            // Retain the last combat pose and momentum, then let gravity turn the heavy head down.
            if (_fallVelocity.LengthSquared() > 144f) _fallVelocity = _fallVelocity.SafeNormalize(Vector2.Zero) * 12f;
            if (_fallVelocity.LengthSquared() < 4f) _fallVelocity = new Vector2(MathF.Sin(NPC.rotation) * 3f, -5f);
            _fallVelocity.Y = Math.Min(-4f, _fallVelocity.Y);
            _slamSide = MathF.Sin(NPC.rotation) < 0f ? -1f : 1f;
            NPC.Opacity = 1f;
            ChangeState(TridentState.FallingRemnant);
        }
        return false;
    }

    private void UpdateRemnant()
    {
        NPC.life = 1;
        NPC.timeLeft = 60;
        NPC.damage = 0;
        NPC.dontTakeDamage = true;
        NPC.chaseable = false;
        NPC.behindTiles = true;
        NPC.Opacity = 1f;
        if (State == TridentState.FallingRemnant)
        {
            Vector2 oldTip = NPC.Center + GloomSeaTridentTimeline.Direction(NPC.rotation) * GloomSeaTridentTimeline.TipOffset;
            _fallVelocity.X *= .992f;
            _fallVelocity.Y = Math.Min(20f, _fallVelocity.Y + .28f);
            NPC.Center += _fallVelocity;
            NPC.Center = new Vector2(Math.Clamp(NPC.Center.X, 160f, Main.maxTilesX * 16f - 160f), NPC.Center.Y);
            float landingAngle = _slamSide * (MathHelper.Pi - .25f);
            NPC.rotation = NPC.rotation.AngleLerp(landingAngle, .055f);
            Vector2 direction = GloomSeaTridentTimeline.Direction(NPC.rotation);
            Vector2 tip = NPC.Center + direction * GloomSeaTridentTimeline.TipOffset;
            int steps = Math.Max(1, (int)MathF.Ceiling(Vector2.Distance(oldTip, tip) / 3f));
            if (_fallVelocity.Y > 0f)
                for (int i = 0; i <= steps; i++)
                {
                    Vector2 probe = Vector2.Lerp(oldTip, tip, i / (float)steps);
                    if (!Collision.SolidCollision(probe - new Vector2(3f), 6, 6)) continue;
                    if (IsAuthority)
                    {
                        _phaseOrigin = probe - direction * GloomSeaTridentTimeline.TipOffset;
                        NPC.Center = _phaseOrigin;
                        _aim = direction;
                        _fallVelocity = Vector2.Zero;
                        ChangeState(TridentState.PlantedRemnant);
                    }
                    break;
                }
            if (NPC.Center.Y > Main.maxTilesY * 16f - 170f && IsAuthority)
            {
                _phaseOrigin = NPC.Center;
                _aim = direction;
                ChangeState(TridentState.PlantedRemnant);
            }
        }
        else
        {
            NPC.Center = _phaseOrigin + _aim * GloomSeaTridentTimeline.BurialDepth
                * GloomSeaTridentTimeline.Smooth(Clock / GloomSeaTridentTimeline.InsertionTicks);
        }
        UpdateAttackVisuals();
        NPC.ai[2]++;
        if (IsAuthority && (int)Clock % 30 == 0 && State == TridentState.FallingRemnant) NPC.netUpdate = true;
    }

    private static bool TryGetTarget(NPC owner, out Player player)
    {
        player = (uint)owner.target < Main.maxPlayers ? Main.player[owner.target] : null;
        return player != null && player.active && !player.dead;
    }

    private void Retire()
    {
        if (IsAuthority) FloatingStonePillar.Despawn(NPC);
    }

    private void UpdateBodyBounds()
    {
        Vector2 center = NPC.Center;
        Vector2 direction = GloomSeaTridentTimeline.Direction(NPC.rotation);
        const float length = 286f;
        NPC.width = Math.Max(20, (int)(Math.Abs(direction.X) * length + Math.Abs(direction.Y) * 64f));
        NPC.height = Math.Max(20, (int)(Math.Abs(direction.Y) * length + Math.Abs(direction.X) * 64f));
        NPC.Center = center;
    }

    public override bool CanHitPlayer(Player target, ref int cooldownSlot)
    {
        int ownerIndex = (int)NPC.ai[0] - 1;
        if (AuthoritySkillSystem.IsActiveForNpc(ownerIndex) || NPC.Opacity < .9f
            || (uint)ownerIndex < Main.maxNPCs && Main.npc[ownerIndex].ModNPC is AquariusMirus boss && (boss.IsLaserFenceActive || boss.IsLaserLockActive || boss.IsSideLaserActive)
            || !(State == TridentState.Dashing || State == TridentState.TideReturn && TridentAttackRules.TideDanger(Clock)
                || State == TridentState.Sweeping && GloomSeaTridentTimeline.SweepCanDamage(Clock))) return false;
        if (State == TridentState.TideReturn && !Collision.CanHitLine(NPC.Center, 1, 1, target.Center, 1, 1)) return false;
        Vector2 direction = GloomSeaTridentTimeline.Direction(NPC.rotation);
        Vector2 half = direction * 142f;
        float collisionPoint = 0f;
        return Collision.CheckAABBvLineCollision(target.position, target.Size, NPC.Center - half, NPC.Center + half, 34f, ref collisionPoint);
    }

    public override void SendExtraAI(BinaryWriter writer)
    {
        writer.Write(_initialized);
        writer.Write(_grounded);
        WriteVector(writer, _ground);
        WriteVector(writer, _formation);
        WriteVector(writer, _phaseOrigin);
        WriteVector(writer, _aim);
        WriteVector(writer, _sweepTarget);
        writer.Write(_slamStartRotation);
        writer.Write(_slamSide);
        WriteVector(writer, _fallVelocity);
        WriteAttackState(writer);
        // SyncNPC does not transmit lifeMax; preserve the owner's already-scaled maximum.
        writer.Write(NPC.lifeMax);
        writer.Write(NPC.life);
        writer.Write(NPC.damage);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        bool wasInitialized = _initialized;
        _initialized = reader.ReadBoolean();
        _grounded = reader.ReadBoolean();
        _ground = ReadVector(reader);
        _formation = ReadVector(reader);
        _phaseOrigin = ReadVector(reader);
        _aim = ReadVector(reader).SafeNormalize(Vector2.UnitY);
        _sweepTarget = ReadVector(reader);
        _slamStartRotation = reader.ReadSingle();
        _slamSide = reader.ReadSingle() < 0f ? -1f : 1f;
        _fallVelocity = ReadVector(reader);
        ReadAttackState(reader);
        NPC.lifeMax = Math.Max(1, reader.ReadInt32());
        NPC.life = Math.Clamp(reader.ReadInt32(), 0, NPC.lifeMax);
        NPC.damage = Math.Max(0, reader.ReadInt32());
        NPC.defDamage = NPC.damage;
        _lastCenter = NPC.Center;
        if (!wasInitialized) _lastVisualTick = (int)Clock - 1;
    }

    private static void WriteVector(BinaryWriter writer, Vector2 value) { writer.Write(value.X); writer.Write(value.Y); }
    private static Vector2 ReadVector(BinaryReader reader) => new(reader.ReadSingle(), reader.ReadSingle());
}
