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
    // ai[0]: owner + 1, ai[1]: state, ai[2]: state clock.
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
        NPC.target = owner.target;
        _initialized = true;
        ChangeState(TridentState.Emerging);
    }

    public override bool CheckActive() => false;

    public override void AI()
    {
        NPC.velocity = Vector2.Zero;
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
        if (!boss.CanStartAuthoritySkill) { if (IsAuthority) Retire(); return; }
        NPC.timeLeft = 60;
        NPC.target = owner.target;
        if (!_initialized) return;

        bool ritual = AuthoritySkillSystem.IsActiveForNpc(ownerIndex);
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
                if (Clock >= GloomSeaTridentTimeline.FollowTicks && IsAuthority)
                {
                    _phaseOrigin = NPC.Center;
                    _aim = (player.Center - NPC.Center).SafeNormalize(Vector2.UnitY);
                    ChangeState(TridentState.Charging);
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
                    // Hold the impact, then pull the points free before the follow-up.
                    NPC.Center = _phaseOrigin - _aim * Math.Max(0f, Clock - 15f) * 3f;
                }
                else
                {
                    NPC.Opacity = 1f - Math.Clamp(Clock / 20f, 0f, 1f);
                    MoveTowards(owner.Center + GloomSeaTridentTimeline.FormationOffset, 36f, .12f);
                }
                if (Clock >= GloomSeaTridentTimeline.EmbeddedTicks && IsAuthority) BeginSweep(owner, player);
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
        NPC.rotation = _aim.ToRotation() + MathHelper.PiOver2;
        Vector2 tip = NPC.Center + _aim * (GloomSeaTridentTimeline.Length * .5f - 8f);
        // Sweep the leading edge in small steps so fast motion cannot skip thin terrain.
        for (float distance = 0f; distance <= GloomSeaTridentTimeline.DashSpeed; distance += 2f)
        {
            Vector2 probe = tip + _aim * distance;
            if (!Collision.SolidCollision(probe - new Vector2(6f), 12, 12)) continue;
            NPC.Center += _aim * (distance + 10f);
            if (IsAuthority)
            {
                _grounded = true;
                _phaseOrigin = NPC.Center;
                ChangeState(TridentState.Embedded);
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
        if (!_grounded) NPC.Center = owner.Center + GloomSeaTridentTimeline.FormationOffset;
        _phaseOrigin = NPC.Center;
        _sweepTarget = FindSlamGround(player);
        _slamStartRotation = MathHelper.WrapAngle(NPC.rotation);
        _slamSide = _sweepTarget.X >= NPC.Center.X ? 1f : -1f;
        ChangeState(TridentState.Sweeping);
    }

    private static Vector2 FindSlamGround(Player player)
    {
        float x = Math.Clamp(player.Center.X, 160f, Main.maxTilesX * 16f - 160f);
        int tileX = (int)(x / 16f);
        int startY = Math.Clamp((int)(player.Bottom.Y / 16f), 10, Main.maxTilesY - 11);
        int endY = Math.Min(startY + 80, Main.maxTilesY - 10);
        for (int y = startY; y < endY; y++)
        {
            Tile tile = Main.tile[tileX, y];
            if (WorldGen.SolidOrSlopedTile(tileX, y)
                || tile.HasTile && !tile.IsActuated && Main.tileSolidTop[tile.TileType])
                return new Vector2(x, y * 16f);
        }
        return new Vector2(x, Math.Min(player.Bottom.Y + 600f, Main.maxTilesY * 16f - 160f));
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
            || !(State == TridentState.Dashing || State == TridentState.Sweeping && GloomSeaTridentTimeline.SweepCanDamage(Clock))) return false;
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
        NPC.lifeMax = Math.Max(1, reader.ReadInt32());
        NPC.life = Math.Clamp(reader.ReadInt32(), 0, NPC.lifeMax);
        NPC.damage = Math.Max(0, reader.ReadInt32());
        NPC.defDamage = NPC.damage;
        if (!wasInitialized) _lastVisualTick = (int)Clock - 1;
    }

    private static void WriteVector(BinaryWriter writer, Vector2 value) { writer.Write(value.X); writer.Write(value.Y); }
    private static Vector2 ReadVector(BinaryReader reader) => new(reader.ReadSingle(), reader.ReadSingle());
}
