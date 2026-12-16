using System;
using System.IO;
using Luxcinder.Common.Graphics;
using Luxcinder.Content.Projectiles;
using Luxcinder.Content.World.OlympusRange;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.GameContent.ItemDropRules;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Enemies.GoldenGuards;

public sealed class Guard : ModNPC
{
    private const int Patrol = 0, Aim = 1, Recover = 2, DodgePrep = 3, DodgeAir = 4, DodgeLand = 5,
        ToCover = 6, InCover = 7, Peek = 8;
    internal const float SniperRange = 1280f;
    private const int LockTick = 58, ReleaseTick = 86, DodgePrepTicks = 12;
    private const int ReloadTicks = 115;
    private readonly GoldenSquadTactics _squad = new();
    private GoldenSquadTactics _leader;
    private GoldenSquadOrder _order, _lastSentOrder;
    private GoldenGuardTerrain.Cover _cover;
    private bool _hasCover;
    private Vector2 _lastCover;
    private Vector2 _lastContact;
    private Vector2 _moveGoal;
    private int _soloMemory;
    private int _dodgeCooldown;
    private int _coverCooldown = 58;
    private int _concealTicks;
    private float _footOffset;
    private float _jumpSpeed;
    private float _turretAngle;
    private int _lane, _laneSide, _routeBias;

    private int State => (int)NPC.ai[0];
    private float Timer => NPC.ai[1];
    private Vector2 FeetPivot => NPC.Bottom + new Vector2(0, _footOffset);
    private Vector2 TurretPivot => FeetPivot + new Vector2(0, -NPC.height * .5f).RotatedBy(NPC.rotation);
    private Vector2 Muzzle => TurretPivot + _turretAngle.ToRotationVector2() * 18.35f;
    private Vector2 HeadRecoil
    {
        get
        {
            float remaining = NPC.localAI[3] / 10f;
            Vector2 kick = -NPC.ai[2].ToRotationVector2() * (5.5f * remaining * remaining);
            return new Vector2(kick.X, MathHelper.Clamp(kick.Y, -2f, 2f));
        }
    }
    internal bool OccupiesAttack => State == Aim || State == Recover && Timer < 20;
    internal bool IsEvading => State is DodgePrep or DodgeAir or DodgeLand;

    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = 5;
    }

    public override void SetDefaults()
    {
        NPC.width = 58;
        NPC.height = 52;
        NPC.lifeMax = 90;
        NPC.damage = 16;
        NPC.defense = 10;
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

    public override void OnSpawn(IEntitySource source)
    {
        if (GoldenGuardTargeting.Authority)
            _routeBias = Main.rand.Next(-42, 43);
    }

    internal void SetSquadOrder(GoldenSquadOrder order, GoldenSquadTactics leader = null)
    {
        if (order.ChangedFrom(_lastSentOrder))
        {
            _lastSentOrder = order;
            NPC.netUpdate = true;
        }

        _order = order;
        _leader = leader;
    }

    internal Vector2 DefaultFiringPosition(Vector2 contact, bool visible)
    {
        int flank = NPC.Center.X <= contact.X ? -1 : 1;
        int side = _laneSide == 0 ? flank : _laneSide;
        float gap = 300f + _lane * 146f + _routeBias;
        float currentGap = Math.Abs(NPC.Center.X - contact.X);
        if (_lane == 0 && visible && currentGap >= gap && currentGap <= SniperRange)
            return NPC.Center;

        return new Vector2(contact.X + side * gap, NPC.Center.Y);
    }

    internal void SetSquadLane(int lane, int side)
    {
        if (lane != _lane || _laneSide == 0)
            _laneSide = side;
        _lane = lane;
    }

    internal bool ReadyForSquadShot(Player player)
    {
        if (State != Patrol && State != Peek || Timer < (State == Peek ? 9f : 52f) ||
            State == Peek && Math.Abs(NPC.Center.X - _moveGoal.X) >= 15f || Math.Abs(NPC.velocity.Y) > .8f)
            return false;

        float distance = Vector2.DistanceSquared(player.Center, NPC.Center);
        return distance is >= 120f * 120f and <= SniperRange * SniperRange &&
            !GoldenGuardTerrain.NearOtherGuard(NPC, NPC.Center, 64f) && CanSeeFromMuzzle(player);
    }

    public override void AI()
    {
        bool authority = GoldenGuardTargeting.Authority;
        if (_leader?.ActiveGuard == null || _leader == _squad)
            _squad.Update(this);
        Player player = GoldenGuardTargeting.GetCombatTarget(NPC, _order, out Vector2 home);

        bool visible = player != null && GoldenGuardTargeting.CanSee(NPC, player);
        if (visible)
        {
            _lastContact = player.Center;
            _soloMemory = 70;
        }
        else if (_soloMemory > 0)
            _soloMemory--;

        Vector2 contact = visible ? player.Center :
            _order.Paired && player != null ? _order.LastSeen :
            !_order.Paired && _soloMemory > 0 && player != null ? _lastContact : home;
        float bank = 0f, feetGap = 0f;
        bool grounded = Math.Abs(NPC.velocity.Y) < .8f &&
            GoldenGuardTerrain.TryGetStance(NPC, out bank, out feetGap) && feetGap < 9f;
        NPC.ai[1]++;
        UpdatePose(grounded ? bank : 0f, grounded ? feetGap : 0f);
        TrackTurret(player, contact, visible);
        if (authority)
        {
            _dodgeCooldown = Math.Max(0, _dodgeCooldown - 1);
            _coverCooldown = Math.Max(0, _coverCooldown - 1);
            if (!IsEvading && _dodgeCooldown == 0 && grounded)
                TryDodgeFromNearbyPlayer();
        }

        switch (State)
        {
            case Aim:
                UpdateAim(player, visible, authority);
                break;
            case Recover:
                if (_hasCover && Timer >= 19)
                    MoveOnGround(_moveGoal, 1.9f);
                else
                    NPC.velocity.X *= .82f;

                if (authority && Timer >= ReloadTicks)
                {
                    if (_hasCover && Vector2.DistanceSquared(NPC.Center, _cover.Hide) < 42f * 42f)
                        Enter(InCover);
                    else if (_hasCover)
                        AbandonCover();
                    else
                        Enter(Patrol);
                }
                break;
            case DodgePrep:
                NPC.velocity.X *= .65f;
                if (authority && Timer >= DodgePrepTicks)
                {
                    if (grounded && GoldenGuardTerrain.TryValidateEvade(NPC, _moveGoal, out Vector2 launch))
                    {
                        _jumpSpeed = Math.Abs(launch.X);
                        NPC.velocity = launch;
                        Enter(DodgeAir);
                    }
                    else
                        Enter(DodgeLand);
                }
                break;
            case DodgeAir:
                // Brake before the reserved landing so the native jump cannot overshoot a ledge.
                float remaining = _moveGoal.X - NPC.Center.X;
                NPC.velocity.X = MathHelper.Clamp(remaining * .35f, -_jumpSpeed, _jumpSpeed);
                if (authority && Timer >= 5 && (grounded || Timer > 63))
                {
                    NPC.velocity.X *= .35f;
                    Enter(DodgeLand);
                }
                break;
            case DodgeLand:
                NPC.velocity.X *= .72f;
                if (authority && Timer >= 29)
                    Enter(Patrol);
                break;
            case ToCover:
                MoveOnGround(_moveGoal, 2.75f);
                if (authority && Math.Abs(NPC.Center.X - _moveGoal.X) < 12)
                    Enter(InCover);
                else if (authority && Timer > 95)
                    AbandonCover();
                break;
            case InCover:
                NPC.velocity.X *= .76f;
                if (authority && Timer >= _concealTicks && player != null)
                {
                    _moveGoal = _cover.Peek;
                    Enter(Peek);
                }
                else if (authority && Timer > 88)
                    AbandonCover();
                break;
            case Peek:
                MoveOnGround(_moveGoal, 2.45f);
                if (authority && Timer > 94)
                    AbandonCover();
                else if (authority && CanBeginShot(player))
                    BeginAim(player);
                break;
            default:
                PatrolOrFindCover(player, contact, visible, grounded, authority);
                break;
        }

        if (!Main.dedServ)
            UpdateAttackFeedback();
    }

    private void PatrolOrFindCover(Player player, Vector2 contact, bool visible, bool grounded, bool authority)
    {
        Vector2 position = _order.Paired ? _order.Position : contact;
        if (!_order.Paired && visible)
            position = DefaultFiringPosition(contact, visible);

        if (authority && _coverCooldown == 0 && grounded && player != null && !_order.MayFire &&
            Vector2.DistanceSquared(NPC.Center, contact) < 400f * 400f)
        {
            _coverCooldown = 94;
            if (GoldenGuardTerrain.TryChooseCover(NPC, contact, _lastCover, out _cover))
            {
                _lastCover = _moveGoal = _cover.Hide;
                _hasCover = true;
                _concealTicks = Main.rand.Next(18, 34);
                Enter(ToCover);
                return;
            }
        }

        if (authority && CanBeginShot(player))
            BeginAim(player);
        else
            MoveOnGround(position, (player == null ? 1.75f : 2.35f) + _routeBias * .005f);
    }

    private void MoveOnGround(Vector2 position, float speed)
    {
        if (State == Patrol)
        {
            foreach (NPC other in Main.ActiveNPCs)
            {
                if (other.whoAmI == NPC.whoAmI || other.ModNPC is not Guard ||
                    Math.Abs(other.Center.Y - NPC.Center.Y) > 50f)
                    continue;
                float gap = NPC.Center.X - other.Center.X;
                if (Math.Abs(gap) >= 77f)
                    continue;
                int side = gap == 0f ? (NPC.whoAmI < other.whoAmI ? -1 : 1) : Math.Sign(gap);
                position.X = NPC.Center.X + side * 96f;
                break;
            }
        }

        if (Math.Abs(position.X - NPC.Center.X) < 11f)
        {
            NPC.velocity.X *= .78f;
            return;
        }

        GoldenGuardTargeting.WalkToward(NPC, position, speed);
        NPC.spriteDirection = -NPC.direction;
    }

    private bool CanBeginShot(Player player) =>
        player != null && (!_order.Paired || _order.MayFire) && ReadyForSquadShot(player) &&
        OlympusEncounterNPC.CanStartAttack(NPC);

    private void BeginAim(Player player)
    {
        Face(player.Center);
        NPC.ai[2] = (player.Center - TurretPivot).ToRotation();
        Enter(Aim);
    }

    private void UpdateAim(Player player, bool visible, bool authority)
    {
        NPC.velocity.X *= .62f;
        if (authority && (!visible || !CanSeeFromMuzzle(player) ||
            Vector2.DistanceSquared(player.Center, NPC.Center) > (SniperRange + 95f) * (SniperRange + 95f)))
        {
            FinishAim(false);
            return;
        }

        if (Timer < LockTick && visible)
        {
            Face(player.Center);
            NPC.ai[2] = _turretAngle;
        }
        if (Timer == LockTick && authority)
            NPC.netUpdate = true;

        Vector2 aim = NPC.ai[2].ToRotationVector2();
        if (!Main.dedServ)
        {
            float charge = MathHelper.Clamp(Timer / ReleaseTick, 0f, 1f);
            Lighting.AddLight(Muzzle, .46f * charge, .19f * charge, .035f);
        }

        if (!authority || Timer < ReleaseTick)
            return;

        Vector2 muzzle = Muzzle;
        bool fired = OlympusEncounters.HasClearLine(muzzle, muzzle + aim * 32f);
        if (fired)
        {
            int group = NPC.GetGlobalNPC<OlympusEncounterNPC>().Group;
            Projectile.NewProjectile(NPC.GetSource_FromAI(), muzzle, aim * GoldenLaser.GuardLaunchSpeed,
                ModContent.ProjectileType<GoldenLaser>(), 16, 2f, Main.myPlayer, ai1: group);
            NPC.ai[3]++;
        }

        FinishAim(fired);
    }

    private void FinishAim(bool fired)
    {
        if (_hasCover)
            _moveGoal = _cover.Hide;
        if (_order.Paired)
            _leader?.FinishShot(fromDome: false, fired, NPC.whoAmI);
        Enter(Recover);
    }

    private void TryDodge(Player threat)
    {
        _dodgeCooldown = 32;
        if (!GoldenGuardTerrain.TryChooseEvade(NPC, threat.Center, out Vector2 landing, out _))
            return;

        if (State == Aim && _order.Paired)
            _leader?.FinishShot(fromDome: false, fired: false);

        _hasCover = false;
        _moveGoal = landing;
        _dodgeCooldown = 155;
        _coverCooldown = 34;
        NPC.direction = landing.X >= NPC.Center.X ? 1 : -1;
        NPC.spriteDirection = -NPC.direction;
        Enter(DodgePrep);
    }

    private void TryDodgeFromNearbyPlayer()
    {
        Player threat = null;
        float nearest = 106f * 106f;
        foreach (Player candidate in Main.ActivePlayers)
        {
            float distance = Vector2.DistanceSquared(NPC.Center, candidate.Center);
            if (candidate.dead || candidate.ghost || distance >= nearest || !GoldenGuardTargeting.CanSee(NPC, candidate))
                continue;

            threat = candidate;
            nearest = distance;
        }

        if (threat != null)
            TryDodge(threat);
    }

    private void AbandonCover()
    {
        _hasCover = false;
        _coverCooldown = 84;
        Enter(Patrol);
    }

    private void Face(Vector2 target)
    {
        NPC.direction = target.X >= NPC.Center.X ? 1 : -1;
        NPC.spriteDirection = -NPC.direction;
    }

    private bool CanSeeFromMuzzle(Player player)
    {
        Vector2 origin = TurretPivot + (player.Center - TurretPivot).SafeNormalize(Vector2.UnitX) * 18.35f;
        return OlympusEncounters.HasClearLine(origin, player.Center);
    }

    private void TrackTurret(Player player, Vector2 contact, bool visible)
    {
        bool committed = State == Aim && Timer >= LockTick || State == Recover && Timer <= 10;
        float target = committed ? NPC.ai[2] : player != null && (visible || _soloMemory > 0 || _order.Paired)
            ? (contact - TurretPivot).ToRotation()
            : NPC.rotation + (NPC.spriteDirection == 1 ? MathHelper.Pi : 0f);
        float delta = MathHelper.WrapAngle(target - _turretAngle);
        _turretAngle = MathHelper.WrapAngle(_turretAngle + MathHelper.Clamp(delta, -.12f, .12f));
    }

    private void UpdatePose(float tilt, float offset)
    {
        float lean = State switch
        {
            DodgePrep => NPC.direction * .20f * MathHelper.Clamp(Timer / DodgePrepTicks, 0f, 1f),
            DodgeAir => MathHelper.Clamp(NPC.velocity.X * .043f, -.24f, .24f),
            DodgeLand => -NPC.direction * .13f * (1f - MathHelper.Clamp(Timer / 22f, 0f, 1f)),
            Aim => NPC.direction * .085f,
            _ => MathHelper.Clamp(NPC.velocity.X * .024f, -.12f, .12f)
        };
        NPC.rotation = MathHelper.Lerp(NPC.rotation, MathHelper.Clamp(tilt + lean, -.67f, .67f), .21f);
        _footOffset = MathHelper.Lerp(_footOffset, offset, .26f);
    }

    public override bool CanHitPlayer(Player target, ref int cooldownSlot) => !IsEvading;

    public override void SendExtraAI(BinaryWriter writer)
    {
        _order.Write(writer);
        writer.Write(_moveGoal.X);
        writer.Write(_moveGoal.Y);
        writer.Write(_hasCover);
        writer.Write(_jumpSpeed);
        writer.Write((sbyte)_routeBias);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        _order = GoldenSquadOrder.Read(reader);
        _moveGoal = new Vector2(reader.ReadSingle(), reader.ReadSingle());
        _hasCover = reader.ReadBoolean();
        _jumpSpeed = reader.ReadSingle();
        _routeBias = reader.ReadSByte();
    }

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        Texture2D texture = TextureAssets.Npc[Type].Value;
        Rectangle frame = NPC.frame;
        SpriteEffects flip = NPC.spriteDirection == 1 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
        Color tint = NPC.GetAlpha(drawColor);
        const int headHeight = 24, neckStart = 20, collarWidth = 18;
        Rectangle body = new(frame.X, frame.Y + headHeight, frame.Width, frame.Height - headHeight);
        Rectangle collar = new(frame.X + (frame.Width - collarWidth) / 2, frame.Y + neckStart,
            collarWidth, headHeight - neckStart);
        Rectangle head = new(frame.X, frame.Y, frame.Width, headHeight);
        spriteBatch.Draw(texture, FeetPivot - screenPos, body, tint, NPC.rotation,
            new Vector2(frame.Width * .5f, body.Height), 1f, flip, 0f);
        spriteBatch.Draw(texture, FeetPivot - screenPos, collar, tint, NPC.rotation,
            new Vector2(collar.Width * .5f, frame.Height - neckStart), 1f, flip, 0f);

        bool faceLeft = MathF.Cos(_turretAngle) < 0f;
        float headAngle = MathHelper.WrapAngle(_turretAngle - (faceLeft ? MathHelper.Pi : 0f));
        // The barrel ends at (16,-9) in the right-facing head frame.
        headAngle += faceLeft ? -.5124f : .5124f;
        spriteBatch.Draw(texture, TurretPivot + HeadRecoil - screenPos, head, tint, headAngle,
            new Vector2(frame.Width * .5f, frame.Height - NPC.height * .5f), 1f,
            faceLeft ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0f);
        return false;
    }

    public override void PostDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        Vector2 direction = NPC.ai[2].ToRotationVector2();
        if (State == Aim)
        {
            float charge = MathHelper.Clamp(Timer / ReleaseTick, 0f, 1f);
            LaserOriginVeilFx.Draw(spriteBatch, screenPos, Muzzle,
                MathHelper.Lerp(17f, 27f, charge), charge * .30f,
                new Color(213, 105, 30), new Color(255, 211, 104));
            GoldenAttackEffects.DrawCharge(spriteBatch, screenPos, Muzzle, direction, Timer, LockTick, ReleaseTick, SniperRange, 0f);
        }
        else if (NPC.localAI[3] > 0f)
            GoldenAttackEffects.DrawDischarge(spriteBatch, screenPos, Muzzle + HeadRecoil, direction, 10f - NPC.localAI[3], 0f);
    }

    private void Enter(int state)
    {
        NPC.ai[0] = state;
        NPC.ai[1] = 0;
        NPC.netUpdate = true;
    }

    private void UpdateAttackFeedback()
    {
        if (NPC.localAI[0] != State)
        {
            if (State == Aim)
                SoundEngine.PlaySound(SoundID.Item15 with { Volume = .50f }, Muzzle);
            if (State == DodgeAir || State == DodgeLand)
            {
                SoundEngine.PlaySound(SoundID.Item35 with { Volume = .38f, Pitch = State == DodgeLand ? -.34f : .24f }, FeetPivot);
                for (int i = 0; i < 5; i++)
                    Dust.NewDustPerfect(FeetPivot, DustID.Stone,
                        new Vector2(Main.rand.NextFloat(-2.4f, 2.4f), Main.rand.NextFloat(-1.9f, -.5f)), Scale: .8f);
            }
        }
        if (NPC.localAI[1] != NPC.ai[3] && State == Recover && Timer < 10f)
        {
            SoundEngine.PlaySound(SoundID.Item12 with { Volume = .68f, Pitch = -.38f }, Muzzle);
            NPC.localAI[3] = 10f - Timer;
        }
        else if (NPC.localAI[3] > 0f)
            NPC.localAI[3]--;

        NPC.localAI[0] = State;
        NPC.localAI[1] = NPC.ai[3];
        UpdateMovementSound();
    }

    private void UpdateMovementSound()
    {
        if (NPC.velocity.Y == 0f && Math.Abs(NPC.velocity.X) > 0.6f)
        {
            NPC.localAI[2]++;
            if (NPC.localAI[2] >= 24f)
            {
                NPC.localAI[2] = 0f;
                SoundEngine.PlaySound(SoundID.Item35 with { Pitch = -0.5f, Volume = 0.65f }, NPC.Center);
            }
        }
        else
        {
            NPC.localAI[2] = 0f;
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
