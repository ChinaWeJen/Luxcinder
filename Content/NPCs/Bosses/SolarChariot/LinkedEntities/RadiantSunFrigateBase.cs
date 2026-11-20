using System;
using System.IO;
using Luxcinder.Content.NPCs.Core.BossPhysics;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria.GameContent;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.SolarChariot.LinkedEntities;

public abstract class RadiantSunFrigateBase : ModNPC
{
    private enum EscortState : byte
    {
        Formation,
        Windup,
        Firing,
        Recover
    }

    private static readonly BossFlightProfile FormationFlight = new(
        maxSpeed: 15f,
        acceleration: 0.55f,
        braking: 0.82f,
        turningAcceleration: 1.05f,
        arrivalRadius: 130f,
        targetLeadTicks: 2f);

    private static readonly BossFlightProfile AttackFlight = new(
        maxSpeed: 18f,
        acceleration: 0.72f,
        braking: 0.95f,
        turningAcceleration: 1.20f,
        arrivalRadius: 105f,
        targetLeadTicks: 3f);

    private static readonly BossFlightProfile RecoverFlight = new(
        maxSpeed: 20f,
        acceleration: 0.78f,
        braking: 1.05f,
        turningAcceleration: 1.32f,
        arrivalRadius: 145f,
        targetLeadTicks: 2f);

    private static readonly BossHoverProfile FormationHover = new(
        horizontalAmplitude: 34f,
        verticalAmplitude: 20f,
        horizontalFrequency: 0.024f,
        verticalFrequency: 0.033f,
        secondaryMotionStrength: 0.32f);

    private readonly ChariotFlight _flight = new();
    private float _motionClock;

    public override bool IsLoadingEnabled(Mod mod) => BossContentAvailability.SolarChariot;

    private ref float ParentLink => ref NPC.ai[0];
    private ref float FormationSlot => ref NPC.ai[1];
    private ref float StateValue => ref NPC.ai[2];
    private ref float StateTimer => ref NPC.ai[3];

    private EscortState State
    {
        get => (EscortState)Math.Clamp((int)StateValue, 0, (int)EscortState.Recover);
        set => StateValue = (float)value;
    }

    protected int Slot => Math.Clamp((int)MathF.Round(FormationSlot), 0, 2);

    protected abstract int EscortWidth { get; }
    protected abstract int EscortHeight { get; }
    protected abstract int EscortLife { get; }
    protected abstract int EscortDamage { get; }
    protected abstract int EscortDefense { get; }
    protected abstract int FormationDuration { get; }
    protected abstract int WindupDuration { get; }
    protected abstract int FiringDuration { get; }
    protected abstract int RecoverDuration { get; }

    protected virtual float AttackAdvance => 250f;
    protected virtual float AttackLaneSpacing => 250f;
    protected virtual float AttackVerticalBias => -50f;

    private bool IsAuthority => Main.netMode != NetmodeID.MultiplayerClient;

    public sealed override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = 1;
        NPCID.Sets.TrailCacheLength[Type] = 8;
        NPCID.Sets.TrailingMode[Type] = 0;
    }

    public sealed override void SetDefaults()
    {
        NPC.width = EscortWidth * 2;
        NPC.height = EscortHeight + 20;
        NPC.lifeMax = EscortLife;
        NPC.damage = EscortDamage;
        NPC.defDamage = EscortDamage;
        NPC.defense = EscortDefense;
        NPC.HitSound = SoundID.NPCHit4;
        NPC.DeathSound = SoundID.NPCDeath14;
        NPC.value = 0f;
        NPC.npcSlots = 0f;
        NPC.knockBackResist = 0f;
        NPC.aiStyle = -1;
        NPC.noGravity = true;
        NPC.noTileCollide = true;
        NPC.lavaImmune = true;
        NPC.netAlways = true;
        NPC.alpha = 255;
    }

    public sealed override void ApplyDifficultyAndPlayerScaling(int numPlayers, float balance, float bossAdjustment)
    {
        float playerScale = 1f + Math.Clamp(numPlayers - 1, 0, 7) * 0.10f;
        float damageScale = Main.masterMode ? 1.45f : Main.expertMode ? 1.20f : 1f;
        NPC.lifeMax = Math.Max(1, (int)MathF.Round(EscortLife * playerScale));
        NPC.damage = Math.Max(1, (int)MathF.Round(EscortDamage * damageScale));
        NPC.defDamage = NPC.damage;
    }

    public sealed override void OnSpawn(Terraria.DataStructures.IEntitySource source)
    {
        _motionClock = NPC.whoAmI * 41f;
    }

    public sealed override void SendExtraAI(BinaryWriter writer)
    {
        writer.Write(_motionClock);
        _flight.WriteSnapshot(writer);
    }

    public sealed override void ReceiveExtraAI(BinaryReader reader)
    {
        _motionClock = reader.ReadSingle();
        _flight.ReadSnapshot(reader);
    }

    public sealed override void AI()
    {
        _motionClock++;

        if (!TryGetParent(out NPC parent))
        {
            HandleMissingParent();
            return;
        }

        NPC.alpha = Math.Max(0, NPC.alpha - 20);
        NPC.target = parent.target;
        if (IsAuthority && parent.ModNPC is SolarChariot chariot && !chariot.EscortsMayAttack
            && (State == EscortState.Windup || State == EscortState.Firing))
            SetState(EscortState.Formation);

        if (!TryGetTarget(parent, out Player target))
        {
            MoveInFormation(parent, FormationFlight);
            if (IsAuthority && State != EscortState.Formation)
                SetState(EscortState.Formation);

            _flight.UpdateAttitude(NPC);
            UpdateVisuals(null);
            return;
        }

        switch (State)
        {
            case EscortState.Formation:
                RunFormation(parent);
                break;
            case EscortState.Windup:
                RunWindup(parent, target);
                break;
            case EscortState.Firing:
                RunFiring(parent, target);
                break;
            case EscortState.Recover:
                RunRecover(parent);
                break;
        }

        _flight.UpdateAttitude(NPC);
        if (IsAuthority && (int)_motionClock % 120 == 0) NPC.netUpdate = true;
        UpdateVisuals(target);
    }

    public sealed override bool CheckActive() => false;

    public sealed override bool CanHitPlayer(Player target, ref int cooldownSlot) => false;

    protected abstract bool IsFiringTick(int tick);

    protected abstract void FireVolley(Player target, int tick);

    protected Vector2 GetMuzzle(int barrel)
        => NPC.Center + new Vector2(barrel % 2 == 0 ? -NPC.width * 0.22f : NPC.width * 0.22f,
            NPC.height * 0.14f).RotatedBy(NPC.rotation);

    protected Vector2 GetAimDirection(Player target, float projectileSpeed, float maximumLeadTicks)
    {
        return BossMotion.GetInterceptDirection(
            NPC.Center,
            target.Center,
            target.velocity,
            projectileSpeed,
            maximumLeadTicks);
    }

    protected void SpawnProjectile<TProjectile>(
        Vector2 position,
        Vector2 velocity,
        float damageFactor,
        float knockback = 1f)
        where TProjectile : ModProjectile
    {
        if (!IsAuthority)
            return;

        int damage = Math.Max(1, (int)MathF.Round(NPC.defDamage * damageFactor));
        Projectile.NewProjectile(
            NPC.GetSource_FromAI(),
            position,
            velocity,
            ModContent.ProjectileType<TProjectile>(),
            damage,
            knockback,
            Main.myPlayer, ParentLink);
    }

    private void RunFormation(NPC parent)
    {
        MoveInFormation(parent, FormationFlight);
        StateTimer++;

        int staggeredDuration = FormationDuration + Slot * 18;
        if (StateTimer >= staggeredDuration && IsAuthority
            && parent.ModNPC is SolarChariot chariot && chariot.EscortsMayAttack)
            SetState(EscortState.Windup);
    }

    private void RunWindup(NPC parent, Player target)
    {
        MoveToAttackPosition(parent, target);
        StateTimer++;

        if (StateTimer >= WindupDuration && IsAuthority)
            SetState(EscortState.Firing);
    }

    private void RunFiring(NPC parent, Player target)
    {
        MoveToAttackPosition(parent, target);
        StateTimer++;

        int tick = (int)StateTimer;
        if (IsFiringTick(tick))
        {
            if (IsAuthority)
                FireVolley(target, tick);
            if (Main.netMode != NetmodeID.Server)
                SpawnMuzzleFlash(target);
        }

        if (StateTimer >= FiringDuration && IsAuthority)
            SetState(EscortState.Recover);
    }

    private void RunRecover(NPC parent)
    {
        MoveInFormation(parent, RecoverFlight);
        StateTimer++;

        if (StateTimer >= RecoverDuration && IsAuthority)
            SetState(EscortState.Formation);
    }

    private void MoveInFormation(NPC parent, in BossFlightProfile flightProfile)
    {
        Vector2 slotOffset = GetFormationOffset(Slot).RotatedBy(parent.rotation * 0.35f);
        Vector2 anchor = parent.Center + slotOffset;
        anchor += BossMotion.GetHoverOffset(_motionClock, NPC.whoAmI + Slot * 37, FormationHover);
        _flight.Arrive(NPC, anchor, parent.velocity, flightProfile);
    }

    private void MoveToAttackPosition(NPC parent, Player target)
    {
        Vector2 forward = (target.Center - parent.Center).SafeNormalize(Vector2.UnitY);
        Vector2 lateral = new(-forward.Y, forward.X);
        float lane = Slot - 1f;
        Vector2 attackOffset = forward * AttackAdvance
            + lateral * (lane * AttackLaneSpacing)
            + Vector2.UnitY * AttackVerticalBias;
        Vector2 anchor = parent.Center + attackOffset;

        _flight.Arrive(NPC, anchor, parent.velocity, AttackFlight);
    }

    internal static Vector2 GetFormationOffset(int slot)
    {
        return slot switch
        {
            0 => new Vector2(-500f, -185f),
            1 => new Vector2(0f, -230f),
            _ => new Vector2(500f, -185f)
        };
    }

    private bool TryGetParent(out NPC parent)
    {
        int parentIndex = (int)ParentLink - 1;
        if (parentIndex < 0 || parentIndex >= Main.maxNPCs)
        {
            parent = null!;
            return false;
        }

        parent = Main.npc[parentIndex];
        return parent.active && parent.type == ModContent.NPCType<SolarChariot>();
    }

    private static bool TryGetTarget(NPC parent, out Player target)
    {
        int targetIndex = parent.target;
        if (targetIndex < 0 || targetIndex >= Main.maxPlayers)
        {
            target = null!;
            return false;
        }

        target = Main.player[targetIndex];
        return target.active && !target.dead;
    }

    private void SetState(EscortState nextState)
    {
        if (!IsAuthority)
            return;

        State = nextState;
        StateTimer = 0f;
        NPC.netUpdate = true;
    }

    private void HandleMissingParent()
    {
        NPC.damage = 0;
        NPC.velocity *= 0.88f;

        if (!IsAuthority)
        {
            NPC.alpha = Math.Min(255, NPC.alpha + 12);
            return;
        }

        NPC.life = 0;
        NPC.active = false;
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.SyncNPC, -1, -1, null, NPC.whoAmI);
    }

    public sealed override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        Texture2D texture = TextureAssets.Npc[Type].Value;
        float scale = NPC.width / (float)texture.Width;
        Vector2 origin = texture.Size() * 0.5f;
        Main.EntitySpriteDraw(texture, NPC.Center - screenPos, null, drawColor * NPC.Opacity,
            NPC.rotation, origin, scale, SpriteEffects.None);
        return false;
    }

    private void UpdateVisuals(Player target)
    {
        if (Main.netMode == NetmodeID.Server)
            return;

        Lighting.AddLight(NPC.Center, 1.05f, 0.62f, 0.12f);
        PlayStateTransitionVisuals();

        int dustRate = State == EscortState.Windup ? 3 : State == EscortState.Firing ? 2 : 8;
        if (Main.rand.NextBool(dustRate))
        {
            Vector2 exhaustDirection = (-_flight.Acceleration - NPC.velocity * 0.1f).SafeNormalize(-Vector2.UnitY);
            Vector2 position = NPC.Center + new Vector2(Main.rand.NextBool() ? -NPC.width * 0.17f : NPC.width * 0.17f,
                -NPC.height * 0.12f).RotatedBy(NPC.rotation);
            Dust dust = Dust.NewDustPerfect(
                position,
                Main.rand.NextBool(4) ? DustID.Enchanted_Gold : DustID.GoldFlame,
                exhaustDirection * Main.rand.NextFloat(1.2f, 3.6f) + Main.rand.NextVector2Circular(0.7f, 0.7f),
                110,
                default,
                Main.rand.NextFloat(1.0f, 1.65f));
            dust.noGravity = true;
        }

        if (target != null && State == EscortState.Windup && StateTimer % 5f == 0f)
        {
            Vector2 ringOffset = Main.rand.NextVector2CircularEdge(42f, 28f);
            Dust dust = Dust.NewDustPerfect(
                NPC.Center + ringOffset,
                DustID.GoldFlame,
                -ringOffset * 0.09f,
                90,
                default,
                1.25f);
            dust.noGravity = true;
        }
    }

    private void PlayStateTransitionVisuals()
    {
        int stateMarker = (int)State + 1;
        if ((int)NPC.localAI[0] == stateMarker)
            return;

        NPC.localAI[0] = stateMarker;
        if (State == EscortState.Windup)
        {
            SoundEngine.PlaySound(SoundID.Item15 with { Volume = 0.52f, Pitch = -0.18f + Slot * 0.08f }, NPC.Center);
            SpawnEnergyRing(12, 46f, inward: true);
        }
        else if (State == EscortState.Firing)
        {
            SoundEngine.PlaySound(SoundID.Item12 with { Volume = 0.62f, Pitch = -0.08f + Slot * 0.06f }, NPC.Center);
            SpawnEnergyRing(10, 34f, inward: false);
        }
    }

    private void SpawnMuzzleFlash(Player target)
    {
        Vector2 direction = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitY);
        Vector2 position = GetMuzzle((int)StateTimer);
        for (int i = 0; i < 5; i++)
        {
            Dust dust = Dust.NewDustPerfect(
                position,
                DustID.Enchanted_Gold,
                direction.RotatedBy(Main.rand.NextFloat(-0.22f, 0.22f)) * Main.rand.NextFloat(1.5f, 4.5f),
                60,
                default,
                Main.rand.NextFloat(1.15f, 1.65f));
            dust.noGravity = true;
        }
    }

    private void SpawnEnergyRing(int count, float radius, bool inward)
    {
        for (int i = 0; i < count; i++)
        {
            Vector2 offset = Vector2.UnitX.RotatedBy(MathHelper.TwoPi * i / count) * radius;
            Vector2 velocity = offset.SafeNormalize(Vector2.UnitX) * (inward ? -2.4f : 3.2f);
            Dust dust = Dust.NewDustPerfect(NPC.Center + offset, DustID.GoldFlame, velocity, 80, default, 1.35f);
            dust.noGravity = true;
        }
    }
}
