using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.World.OlympusRange;

[LegacyName("OlympusCrossingShark")]
public sealed class OlympusDarkSeaShark : ModNPC
{
    internal const int SharkWaterDepth = 110;
    internal const int DeepWaterDepth = 300;
    private const int DepthPerExtraShark = 100;
    private const float SpawnSpacing = 1600f;
    private const float ChaseRange = 1300f;
    private const float PatrolSpeed = 2.7f;
    private const float ChaseSpeed = 5.5f;
    private const int SchoolIdSlot = 1; // Unused by vanilla shark AI.
    private static int _nextSchoolId;

    private float SchoolId => NPC.ai[SchoolIdSlot];
    private int PositionInSchool => (int)NPC.ai[0];
    private ref float PatrolDirection => ref NPC.ai[2];
    private float PatrolDepth => NPC.ai[3];

    public override string Texture => $"Terraria/Images/NPC_{NPCID.Shark}";

    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = Main.npcFrameCount[NPCID.Shark];
    }

    public override void SetDefaults()
    {
        NPC.CloneDefaults(NPCID.Shark);
        AIType = NPCID.Shark;
        AnimationType = NPCID.Shark;
    }

    public override void ModifyNPCLoot(NPCLoot npcLoot)
    {
        foreach (var rule in Main.ItemDropsDB.GetRulesForNPCID(NPCID.Shark, includeGlobalDrops: false))
            npcLoot.Add(rule);
    }

    internal static void TrySpawnNear(Player player)
    {
        int count = SchoolSizeAt(player.Center);
        if (count == 0 || !OlympusDarkSeaHazards.InSea(player))
            return;

        int type = ModContent.NPCType<OlympusDarkSeaShark>();
        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (npc.type == type && (npc.ai[SchoolIdSlot] != 0f) == (count > 1) &&
                Vector2.DistanceSquared(player.Center, npc.Center) < SpawnSpacing * SpawnSpacing)
                return;
        }

        NPC sample = ContentSamples.NpcsByNetId[type];
        float horizontalDistance = (NPC.sWidth + sample.width) * .5f + 96f;
        float verticalDistance = (NPC.sHeight + sample.height) * .5f + 96f;
        int firstHeading = Main.rand.NextBool() ? 1 : -1;
        ReadOnlySpan<Vector2> offsets =
        [
            new(horizontalDistance, 0f), new(horizontalDistance, -64f),
            new(horizontalDistance, 64f), new(horizontalDistance, -128f),
            new(0f, -verticalDistance), new(0f, verticalDistance)
        ];
        foreach (Vector2 offset in offsets)
        {
            for (int side = 0; side < 2; side++)
            {
                int heading = side == 0 ? firstHeading : -firstHeading;
                Vector2 center = player.Center + new Vector2(-heading * offset.X, offset.Y);
                if (SchoolSizeAt(center) == count && SchoolFits(center, count, heading, sample) &&
                    SpawnSchool(center, count, heading, sample))
                    return;
            }
        }
    }

    private static int SchoolSizeAt(Vector2 center)
    {
        int depth = center.ToTileCoordinates().Y - OlympusDarkSea.WaterY;
        if (depth < SharkWaterDepth)
            return 0;
        if (depth < DeepWaterDepth)
            return 1;
        return Math.Min(5, 3 + (depth - DeepWaterDepth) / DepthPerExtraShark);
    }

    private static bool SpawnSchool(Vector2 center, int count, int heading, NPC sample)
    {
        Span<int> spawned = stackalloc int[count];
        int schoolId = count > 1 ? ++_nextSchoolId : 0;
        for (int i = 0; i < count; i++)
        {
            Vector2 position = center + FormationOffset(i, heading);
            int index = NPC.NewNPC(Terraria.Entity.GetSource_NaturalSpawn(), (int)position.X,
                (int)(position.Y + sample.height / 2f), sample.type, ai0: i, ai1: schoolId,
                ai2: schoolId != 0 ? heading : 0, ai3: schoolId != 0 ? center.Y : 0);

            if (index >= Main.maxNPCs)
            {
                for (int j = 0; j < i; j++)
                    Main.npc[spawned[j]].active = false;
                return false;
            }

            spawned[i] = index;
            Main.npc[index].direction = heading;
            Main.npc[index].velocity.X = heading * PatrolSpeed;
        }

        // The spawn is visible to clients once the whole school exists.
        if (Main.netMode == NetmodeID.Server)
        {
            for (int i = 0; i < count; i++)
                NetMessage.SendData(MessageID.SyncNPC, number: spawned[i]);
        }

        return true;
    }

    public override bool PreAI()
    {
        if (SchoolId == 0f)
            return true;

        NPC leader = NPC;
        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (npc.type == Type && npc.ai[SchoolIdSlot] == SchoolId && npc.ai[0] < leader.ai[0])
                leader = npc;
        }

        if (leader == NPC && Main.netMode != NetmodeID.MultiplayerClient)
            UpdateTarget();

        Player target = leader.HasValidTarget ? Main.player[leader.target] : null;
        Vector2 desired;
        if (leader == NPC)
        {
            desired = target is null
                ? PatrolVelocity()
                : SwimToward(target.Center, ChaseSpeed);
        }
        else
        {
            int rank = PositionInSchool - (int)leader.ai[0];
            Vector2 offset = FormationOffset(rank, leader.direction);
            Vector2 destination = leader.Center + leader.velocity * 10f + offset;
            float speed = PatrolSpeed + 1.5f;
            if (target is not null)
            {
                float approach = 1f - MathHelper.Clamp(Vector2.Distance(leader.Center, target.Center) / 240f, 0f, 1f);
                Vector2 flank = target.Center + new Vector2(offset.X * .20f, offset.Y * .55f);
                destination = Vector2.Lerp(destination, flank, approach);
                speed = ChaseSpeed + 1f;
            }

            desired = SwimToward(destination, speed);
        }

        NPC.velocity = Vector2.Lerp(NPC.velocity, KeepInWater(desired), .10f);
        if (Math.Abs(NPC.velocity.X) > .35f)
            NPC.direction = Math.Sign(NPC.velocity.X);
        return false;
    }

    public override bool CanHitPlayer(Player target, ref int cooldownSlot) =>
        SchoolId == 0f || (NPC.wet && OlympusDarkSeaHazards.InSea(target));

    private void UpdateTarget()
    {
        int target = Main.maxPlayers;
        float closest = ChaseRange * ChaseRange;
        foreach (Player player in Main.ActivePlayers)
        {
            float distance = Vector2.DistanceSquared(NPC.Center, player.Center);
            if (distance >= closest || player.ghost || !OlympusDarkSeaHazards.InSea(player) ||
                !Collision.CanHit(NPC.Center, 1, 1, player.Center, 1, 1))
                continue;

            closest = distance;
            target = player.whoAmI;
        }

        if (NPC.target != target)
        {
            NPC.target = target;
            NPC.netUpdate = true;
        }
    }

    private Vector2 PatrolVelocity()
    {
        Vector2 probe = new(PatrolDirection * 56f, 0f);
        if (Main.netMode != NetmodeID.MultiplayerClient && !CanSwimAt(NPC.Center + probe, NPC) &&
            CanSwimAt(NPC.Center - probe, NPC))
        {
            PatrolDirection = -PatrolDirection;
            NPC.netUpdate = true;
        }

        float depthCorrection = MathHelper.Clamp((PatrolDepth - NPC.Center.Y) * .035f, -1.7f, 1.7f);
        return new Vector2(PatrolDirection * PatrolSpeed, depthCorrection);
    }

    private Vector2 SwimToward(Vector2 destination, float speed)
    {
        Vector2 delta = destination - NPC.Center;
        return delta.SafeNormalize(Vector2.Zero) * Math.Min(speed, delta.Length() * .075f);
    }

    private Vector2 KeepInWater(Vector2 velocity)
    {
        Vector2 probe = velocity * 12f;
        if (CanSwimAt(NPC.Center + probe, NPC))
            return velocity;
        if (CanSwimAt(NPC.Center + new Vector2(probe.X, 0f), NPC))
            return new Vector2(velocity.X, 0f);
        if (CanSwimAt(NPC.Center + new Vector2(0f, probe.Y), NPC))
            return new Vector2(0f, velocity.Y);
        return Vector2.Zero;
    }

    private static bool SchoolFits(Vector2 center, int count, int heading, NPC sample)
    {
        for (int i = 0; i < count; i++)
        {
            Vector2 position = center + FormationOffset(i, heading);
            if (!CanSwimAt(position, sample) || IsNearPlayer(position, sample))
                return false;
        }

        return true;
    }

    private static bool IsNearPlayer(Vector2 position, NPC sample)
    {
        foreach (Player player in Main.ActivePlayers)
        {
            Vector2 delta = position - player.Center;
            if (!player.dead && Math.Abs(delta.X) < (NPC.sWidth + sample.width) * .5f &&
                Math.Abs(delta.Y) < (NPC.sHeight + sample.height) * .5f)
                return true;
        }

        return false;
    }

    private static Vector2 FormationOffset(int rank, int heading)
    {
        if (rank == 0)
            return Vector2.Zero;

        int row = (rank + 1) / 2;
        return new Vector2(-heading * row * 74f, (rank % 2 == 0 ? 1 : -1) * (32f + row * 9f));
    }

    private static bool CanSwimAt(Vector2 center, NPC shark)
    {
        Point point = center.ToTileCoordinates();
        if (!WorldGen.InWorld(point.X, point.Y, 6))
            return false;

        Tile tile = Main.tile[point.X, point.Y];
        Vector2 topLeft = center - shark.Size * .5f;
        return tile.LiquidType == LiquidID.Water && tile.LiquidAmount >= 192 &&
            !Collision.SolidCollision(topLeft, shark.width, shark.height);
    }
}

internal sealed class OlympusDarkSeaSharkSpawns : ModSystem
{
    private const int SpawnInterval = 480;

    public override void PostUpdateNPCs()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !OlympusDarkSea.Active ||
            Main.GameUpdateCount % SpawnInterval != 0)
            return;

        // Vanilla spawn candidates are grounded on the seafloor. Sharks need open water.
        foreach (Player player in Main.ActivePlayers)
        {
            if (!player.ghost && OlympusDarkSea.At(player.Center.X))
                OlympusDarkSeaShark.TrySpawnNear(player);
        }
    }
}
