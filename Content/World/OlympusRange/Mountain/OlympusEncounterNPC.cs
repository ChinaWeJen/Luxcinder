using System;
using System.IO;
using Luxcinder.Content.NPCs.Enemies.GoldenGuards;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace Luxcinder.Content.World.OlympusRange;

internal sealed class OlympusEncounterNPC : GlobalNPC
{
    internal const int WormSegments = 5;
    private const float DetectionRange = 560f;
    private const float LeashRange = 680f;
    private const byte Approach = 0, Telegraph = 1, Strike = 2, Recover = 3;

    public override bool InstancePerEntity => true;
    // Native enemies keep their normal behavior unless the encounter controller assigns a group.
    internal int Group { get; private set; }
    internal Vector2 Home { get; private set; }
    private byte _state;
    private short _timer;
    private short _parent = -1;
    private sbyte _facing;
    private Vector2 _aim;

    public override bool AppliesToEntity(NPC entity, bool lateInstantiation) =>
        entity.type == ModContent.NPCType<Guard>() || entity.type == ModContent.NPCType<MechanicalFly>() ||
        entity.type == ModContent.NPCType<HolyRelicDome>() || IsCaveNpc(entity.type);

    private static bool IsCaveNpc(int type) => type is NPCID.GreenSlime or NPCID.BlueSlime or NPCID.BlackSlime or
        NPCID.CaveBat or NPCID.Skeleton or NPCID.UndeadMiner or NPCID.GiantWormHead or NPCID.GiantWormBody or NPCID.GiantWormTail;

    internal void Join(NPC npc, int group, Vector2 origin, int target, int parent = -1)
    {
        Group = group;
        Home = origin;
        _parent = (short)parent;
        _timer = (short)-Main.rand.Next(15, 65);
        npc.target = target;
        if (IsCaveNpc(npc.netID))
        {
            ApplyCaveStats(npc);
            npc.life = npc.lifeMax;
        }

        npc.netUpdate = true;
        if (npc.netID == NPCID.GiantWormHead)
            SpawnSegments(npc);
    }

    private static void ApplyCaveStats(NPC npc)
    {
        (int life, int damage, int defense) = npc.netID switch
        {
            NPCID.GreenSlime => (18, 8, 0),
            NPCID.BlueSlime => (26, 10, 2),
            NPCID.BlackSlime => (48, 16, 5),
            NPCID.CaveBat => (30, 12, 2),
            NPCID.Skeleton => (58, 14, 5),
            NPCID.UndeadMiner => (65, 16, 6),
            NPCID.GiantWormHead => (55, 16, 4),
            _ => (55, 0, 4)
        };
        var difficulty = Main.GameModeInfo;
        npc.lifeMax = (int)(life * difficulty.EnemyMaxLifeMultiplier);
        npc.damage = npc.defDamage = (int)(damage * difficulty.EnemyDamageMultiplier);
        npc.defense = npc.defDefense = (int)(defense * difficulty.EnemyDefenseMultiplier);
        if (npc.netID is NPCID.GiantWormHead or NPCID.GiantWormBody or NPCID.GiantWormTail)
            npc.noGravity = npc.noTileCollide = true;
        else if (npc.netID == NPCID.CaveBat)
        {
            npc.noGravity = true;
            npc.noTileCollide = false;
        }
    }

    public override void SendExtraAI(NPC npc, BitWriter bitWriter, BinaryWriter writer)
    {
        bitWriter.WriteBit(Group != 0);
        if (Group == 0)
            return;

        writer.Write(Group);
        writer.Write(Home.X);
        writer.Write(Home.Y);
        if (!IsCaveNpc(npc.netID))
            return;

        writer.Write(npc.life);
        writer.Write(_state);
        writer.Write(_timer);
        writer.Write(_facing);
        writer.Write(_parent);
        writer.Write(_aim.X);
        writer.Write(_aim.Y);
    }

    public override void ReceiveExtraAI(NPC npc, BitReader bitReader, BinaryReader reader)
    {
        if (!bitReader.ReadBit())
        {
            Group = 0;
            return;
        }

        Group = reader.ReadInt32();
        Home = new Vector2(reader.ReadSingle(), reader.ReadSingle());
        if (!IsCaveNpc(npc.netID))
            return;

        npc.life = reader.ReadInt32();
        _state = reader.ReadByte();
        _timer = reader.ReadInt16();
        _facing = reader.ReadSByte();
        _parent = reader.ReadInt16();
        _aim = new Vector2(reader.ReadSingle(), reader.ReadSingle());
        ApplyCaveStats(npc);
    }

    internal static bool CanStartAttack(NPC npc)
    {
        if (!npc.TryGetGlobalNPC(out OlympusEncounterNPC member) || member.Group == 0)
            return true;

        foreach (NPC other in Main.ActiveNPCs)
        {
            if (other.whoAmI == npc.whoAmI ||
                !other.TryGetGlobalNPC(out OlympusEncounterNPC ally) || ally.Group != member.Group)
                continue;

            if (other.ModNPC is Guard { OccupiesAttack: true } or MechanicalFly { OccupiesAttack: true } or
                HolyRelicDome { OccupiesAttack: true } || ally._state is Telegraph or Strike)
                return false;
        }

        return true;
    }

    public override bool CanHitPlayer(NPC npc, Player target, ref int cooldownSlot)
    {
        if (Group == 0 || !IsCaveNpc(npc.netID))
            return true;

        if (_parent >= 0 || _state != Strike)
            return false;

        if (npc.netID == NPCID.GiantWormHead && Collision.SolidCollision(npc.position, npc.width, npc.height))
            return false;

        return true;
    }

    public override bool PreAI(NPC npc)
    {
        if (Group == 0 || !IsCaveNpc(npc.netID))
            return true;

        if (_parent >= 0)
        {
            FollowWorm(npc);
            return false;
        }

        if (_timer < 1800)
            _timer++;
        bool authority = Main.netMode != NetmodeID.MultiplayerClient;
        npc.TargetClosest(faceTarget: false);
        Player player = npc.HasValidTarget ? Main.player[npc.target] : null;
        bool airborne = npc.netID is NPCID.CaveBat or NPCID.GiantWormHead;
        bool worm = npc.netID == NPCID.GiantWormHead;
        bool slime = npc.netID is NPCID.GreenSlime or NPCID.BlueSlime or NPCID.BlackSlime;
        bool engaged = player != null && !player.dead && !player.ghost &&
            Vector2.DistanceSquared(player.Center, Home) <= LeashRange * LeashRange &&
            Vector2.DistanceSquared(npc.Center, player.Center) <= DetectionRange * DetectionRange;
        bool visible = engaged && GoldenGuardTargeting.CanSee(npc, player);
        if (!engaged && authority && _state is Telegraph or Strike)
            ChangeState(npc, Recover);

        if (_state != Approach && _facing != 0)
            npc.direction = npc.spriteDirection = _facing;

        switch (_state)
        {
            case Approach:
                Vector2 destination = engaged ? player.Center : Home;
                if (worm)
                    MoveTo(npc, destination + new Vector2(0f, 82f), 2.8f, 0.10f);
                else if (airborne)
                    GoldenGuardTargeting.FlyToward(npc, destination + new Vector2(MathF.Sin(_timer * .06f) * 52f, -45f), 3f);
                else if (slime)
                    HopCloser(npc, destination);
                else if (Math.Abs(destination.X - npc.Center.X) > 28)
                    GoldenGuardTargeting.WalkToward(npc, destination, npc.netID == NPCID.Skeleton ? 1.65f : 1.15f);
                else
                    npc.velocity.X *= .8f;

                float attackRange = worm ? 190f : airborne ? 175f : slime ? 117f : 61f;
                if (authority && _timer > 20 && (visible || worm && engaged) &&
                    Vector2.DistanceSquared(npc.Center, player.Center) < attackRange * attackRange && CanStartAttack(npc))
                {
                    Vector2 aim = player.Center;
                    if (worm && !TryGetBurrowExit(npc, player, out aim))
                        break;
                    _facing = (sbyte)(player.Center.X >= npc.Center.X ? 1 : -1);
                    _aim = aim;
                    ChangeState(npc, Telegraph);
                }
                break;

            case Telegraph:
                npc.velocity *= airborne ? new Vector2(.77f) : new Vector2(.72f, 1f);
                int windup = npc.netID switch
                {
                    NPCID.UndeadMiner => 32,
                    NPCID.GiantWormHead => 33,
                    NPCID.CaveBat => 21,
                    NPCID.Skeleton => 23,
                    _ => 19
                };
                ShowTelegraph(npc, worm ? _aim : npc.Center);
                if (authority && _timer >= windup)
                {
                    if (!engaged || !worm && !visible)
                    {
                        ChangeState(npc, Recover);
                        break;
                    }

                    npc.velocity = npc.netID switch
                    {
                        NPCID.GiantWormHead => (_aim - new Vector2(0, 24f) - npc.Center).SafeNormalize(-Vector2.UnitY) * 7.2f,
                        NPCID.CaveBat => (_aim - npc.Center).SafeNormalize(Vector2.UnitY) * 6.4f,
                        NPCID.BlueSlime => new Vector2(_facing * 2.7f, -6.6f),
                        NPCID.BlackSlime => new Vector2(_facing * 3.3f, -3.9f),
                        NPCID.GreenSlime => new Vector2(_facing * 2.6f, -4.5f),
                        NPCID.Skeleton => new Vector2(_facing * 4.2f, npc.velocity.Y),
                        _ => new Vector2(_facing * 3.6f, npc.velocity.Y)
                    };
                    ChangeState(npc, Strike);
                }
                break;

            case Strike:
                if (!airborne && !slime)
                    npc.velocity.X *= .96f;
                int strikeDuration = worm ? 34 : airborne ? 23 : slime ? 38 : 13;
                if (authority && (_timer >= strikeDuration || _timer > 3 &&
                    (npc.collideX || npc.collideY || slime && npc.velocity.Y == 0f)))
                    ChangeState(npc, Recover);
                break;

            case Recover:
                if (worm)
                    MoveTo(npc, _aim + new Vector2(_facing * 80f, 104f), 4.2f, .16f);
                else if (airborne)
                    GoldenGuardTargeting.FlyToward(npc, _aim + new Vector2(_facing * 85f, -60f), 3.6f);
                else
                    npc.velocity.X *= .81f;

                int recovery = npc.netID switch
                {
                    NPCID.GiantWormHead => 72,
                    NPCID.UndeadMiner => 52,
                    NPCID.BlackSlime or NPCID.Skeleton => 42,
                    _ => 29
                };
                if (authority && _timer >= recovery)
                    ChangeState(npc, Approach);
                break;
        }

        if (worm && npc.velocity.LengthSquared() > .1f)
            npc.rotation = npc.velocity.ToRotation() + MathHelper.PiOver2;

        return false;
    }

    private static bool TryGetBurrowExit(NPC npc, Player player, out Vector2 exit)
    {
        int side = npc.Center.X <= player.Center.X ? -1 : 1;
        Point near = (player.Bottom + new Vector2(side * 42f, 0f)).ToTileCoordinates();
        for (int y = near.Y - 1; y < near.Y + 8; y++)
        {
            if (!OlympusEncounters.Solid(near.X, y) || !OlympusEncounters.Solid(near.X, y + 1))
                continue;

            exit = new Vector2(near.X * 16 + 8, y * 16 - 4);
            if (OlympusEncounters.ClearSpace(exit - new Vector2(9, 26), 18, 25))
                return true;
        }

        exit = default;
        return false;
    }

    private void HopCloser(NPC npc, Vector2 destination)
    {
        if (npc.velocity.Y != 0f)
            return;

        npc.velocity.X *= .80f;
        if (_timer < 0 || Math.Abs(destination.X - npc.Center.X) < 30)
            return;

        int direction = Math.Sign(destination.X - npc.Center.X);
        Point forward = (npc.Bottom + new Vector2(direction * (npc.width * .5f + 24f), 0)).ToTileCoordinates();
        if (!OlympusEncounters.Solid(forward.X, forward.Y + 1) &&
            !OlympusEncounters.Solid(forward.X, forward.Y + 2) && !npc.collideX)
            return;

        npc.direction = npc.spriteDirection = direction;
        npc.velocity = new Vector2(direction * 1.3f, npc.netID == NPCID.BlueSlime ? -4.8f : -3.2f);
        _timer = -35;
    }

    private static void MoveTo(NPC npc, Vector2 destination, float speed, float acceleration) =>
        npc.velocity = Vector2.Lerp(npc.velocity, (destination - npc.Center).SafeNormalize(Vector2.Zero) * speed, acceleration);

    private void ChangeState(NPC npc, byte state)
    {
        _state = state;
        _timer = 0;
        npc.netUpdate = true;
    }

    private void ShowTelegraph(NPC npc, Vector2 origin)
    {
        if (Main.dedServ)
            return;

        if (_timer == 1)
            Terraria.Audio.SoundEngine.PlaySound(SoundID.Item15 with { Volume = .45f, Pitch = -.25f }, origin);
        if (_timer % 3 == 0)
        {
            Vector2 position = origin + Main.rand.NextVector2Circular(npc.width * .4f, npc.height * .25f);
            Dust dust = Dust.NewDustPerfect(position, npc.netID == NPCID.GiantWormHead ? DustID.Dirt : DustID.Torch);
            dust.noGravity = true;
        }
    }

    private void SpawnSegments(NPC head)
    {
        int previous = head.whoAmI;
        for (int i = 0; i < WormSegments; i++)
        {
            int type = i == WormSegments - 1 ? NPCID.GiantWormTail : NPCID.GiantWormBody;
            Vector2 start = head.Bottom + new Vector2(0, 12 * (i + 1));
            int index = NPC.NewNPC(head.GetSource_FromAI(), (int)start.X, (int)start.Y, type);
            if (index >= Main.maxNPCs)
                break;

            NPC segment = Main.npc[index];
            segment.realLife = head.whoAmI;
            segment.ai[3] = head.whoAmI;
            segment.GetGlobalNPC<OlympusEncounterNPC>().Join(segment, Group, Home, head.target, previous);
            previous = index;
        }
    }

    private void FollowWorm(NPC npc)
    {
        int headIndex = (int)npc.ai[3];
        if (headIndex < 0 || headIndex >= Main.maxNPCs || _parent >= Main.maxNPCs)
            return;

        NPC parent = Main.npc[_parent];
        NPC head = Main.npc[headIndex];
        if (!parent.active || !head.active || head.type != NPCID.GiantWormHead ||
            !parent.TryGetGlobalNPC(out OlympusEncounterNPC link) || link.Group != Group)
        {
            if (Main.netMode != NetmodeID.MultiplayerClient)
                OlympusEncounters.Remove(npc);
            return;
        }

        npc.realLife = headIndex;
        npc.velocity = Vector2.Zero;
        Vector2 direction = (parent.Center - npc.Center).SafeNormalize(-Vector2.UnitY);
        npc.rotation = direction.ToRotation() + MathHelper.PiOver2;
        npc.Center = parent.Center - direction * (npc.width * .75f);
    }
}
