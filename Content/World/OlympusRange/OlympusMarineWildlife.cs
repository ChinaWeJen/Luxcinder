using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.World.OlympusRange;

internal enum OlympusMarineHabitat { Outside, Crossing, WestCoast, EastCoast }

internal sealed class OlympusMarineWildlife : ModSystem
{
    internal const int CrossingPopulation = 9;
    internal const int CoastalPopulation = 12;
    private const int SpawnInterval = 120;
    private const int SpawnAttempts = 8;

    internal static OlympusMarineHabitat HabitatAt(int x)
    {
        if (x < 8 || x >= Main.maxTilesX - 8) return OlympusMarineHabitat.Outside;
        if (OlympusIsland.IsMarineCoast(x, out bool east))
            return east ? OlympusMarineHabitat.EastCoast : OlympusMarineHabitat.WestCoast;
        return OlympusDarkSea.At(x * 16f) ? OlympusMarineHabitat.Crossing : OlympusMarineHabitat.Outside;
    }

    internal static int Waterline(OlympusMarineHabitat habitat) =>
        habitat == OlympusMarineHabitat.Crossing ? OlympusDarkSea.WaterY : OlympusIsland.SeaLevel;

    public override void PostUpdateNPCs()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || Main.GameUpdateCount % SpawnInterval != 0 ||
            !OlympusIsland.Active && !OlympusDarkSea.Active || OlympusEncounters.EventActive ||
            OlympusDarkSea.VoyageActive && OlympusSeaVoyages.Rebuilding)
            return;

        foreach (Player player in Main.ActivePlayers)
        {
            if (player.dead || player.ghost || player.townNPCs >= 3f) continue;
            Point origin = player.Center.ToTileCoordinates();
            OlympusMarineHabitat habitat = HabitatAt(origin.X);
            if (habitat == OlympusMarineHabitat.Outside || !WorldGen.InWorld(origin.X, origin.Y, 4)) continue;

            int waterY = Waterline(habitat);
            if (origin.Y < waterY - 13 ||
                origin.Y > waterY + 2 && !OlympusMarineEcology.IsWater(Main.tile[origin.X, origin.Y]))
                continue;

            int limit = habitat == OlympusMarineHabitat.Crossing ? CrossingPopulation : CoastalPopulation;
            if (!OlympusMarineEcology.IsPopulated(origin.X, origin.Y, limit, horizontalRange: 125, verticalRange: 65))
                TrySpawnAround(player, origin, habitat, waterY, limit);
        }
    }

    private static void TrySpawnAround(Player player, Point origin, OlympusMarineHabitat habitat, int waterY, int limit)
    {
        int direction = Main.rand.NextBool() ? -1 : 1;
        int offscreenTiles = (NPC.sWidth / 2 + 90) / 16;
        bool nearSurface = origin.Y < waterY + 17;
        for (int attempt = 0; attempt < SpawnAttempts; attempt++)
        {
            int x = origin.X + direction * (offscreenTiles + Main.rand.Next(2, 19));
            int y = nearSurface ? waterY + Main.rand.Next(4, 17) : Math.Max(waterY + 4, origin.Y + Main.rand.Next(-19, 22));
            direction = -direction;
            if (HabitatAt(x) != habitat || !WorldGen.InWorld(x, y, 5) ||
                !OlympusMarineEcology.IsWater(Main.tile[x, y]))
                continue;

            bool night = !Main.dayTime;
            bool roughWater = habitat == OlympusMarineHabitat.Crossing
                ? OlympusDarkSea.StormStrengthAt(x) > .6f
                : Main.raining && Main.maxRaining > .65f;
            ReadOnlySpan<int> swimmers = Swimmers(habitat, y - waterY, night, roughWater);
            int type = swimmers[Main.rand.Next(swimmers.Length)];
            int speciesLimit = type is NPCID.Goldfish or NPCID.Pupfish or NPCID.Seahorse ? 5 : 2;
            if (OlympusMarineEcology.IsPopulated(x, y, limit) ||
                OlympusMarineEcology.IsPopulated(x, y, speciesLimit, type: type))
                continue;

            NPC sample = ContentSamples.NpcsByNetId[type];
            Vector2 center = new(x * 16f + 8f, y * 16f + 8f);
            if (CanSpawnAt(center, sample) && Spawn(player, center, sample)) return;
        }
    }

    internal static ReadOnlySpan<int> Swimmers(OlympusMarineHabitat habitat, int depth, bool night, bool roughWater)
    {
        if (depth <= 23)
        {
            return habitat switch
            {
                OlympusMarineHabitat.WestCoast => night || roughWater
                    ? [NPCID.Seahorse, NPCID.Goldfish, NPCID.Goldfish, NPCID.SeaTurtle]
                    : [NPCID.Goldfish, NPCID.Goldfish, NPCID.Seahorse, NPCID.SeaTurtle, NPCID.Dolphin],
                OlympusMarineHabitat.EastCoast => night
                    ? [NPCID.Seahorse, NPCID.Seahorse, NPCID.PinkJellyfish, NPCID.Pupfish, NPCID.SeaTurtle]
                    : [NPCID.Pupfish, NPCID.Pupfish, NPCID.Seahorse, NPCID.Seahorse, NPCID.SeaTurtle],
                _ => night || roughWater
                    ? [NPCID.BlueJellyfish, NPCID.PinkJellyfish, NPCID.Goldfish, NPCID.Goldfish]
                    : [NPCID.Dolphin, NPCID.Goldfish, NPCID.Goldfish, NPCID.Goldfish, NPCID.SeaTurtle]
            };
        }

        if (depth < OlympusMarineEcology.ReefDepth)
            return habitat switch
            {
                OlympusMarineHabitat.WestCoast => [NPCID.Goldfish, NPCID.Goldfish, NPCID.Seahorse, NPCID.SeaTurtle, NPCID.BlueJellyfish],
                OlympusMarineHabitat.EastCoast => [NPCID.Pupfish, NPCID.Seahorse, NPCID.Seahorse, NPCID.PinkJellyfish, NPCID.Squid],
                _ => [NPCID.Goldfish, NPCID.Goldfish, NPCID.BlueJellyfish, NPCID.PinkJellyfish, NPCID.Squid]
            };

        if (depth < OlympusMarineEcology.SlopeDepth)
        {
            if (night && habitat != OlympusMarineHabitat.EastCoast)
                return [NPCID.PinkJellyfish, NPCID.PinkJellyfish, NPCID.BlueJellyfish, NPCID.Squid];
            return habitat == OlympusMarineHabitat.EastCoast
                ? [NPCID.Squid, NPCID.Squid, NPCID.PinkJellyfish, NPCID.BlueJellyfish]
                : [NPCID.BlueJellyfish, NPCID.BlueJellyfish, NPCID.PinkJellyfish, NPCID.Squid];
        }

        if (depth < 360)
            return habitat == OlympusMarineHabitat.WestCoast
                ? [NPCID.BlueJellyfish, NPCID.BlueJellyfish, NPCID.Squid, NPCID.GreenJellyfish]
                : [NPCID.Squid, NPCID.Squid, NPCID.BlueJellyfish, NPCID.GreenJellyfish];

        return habitat == OlympusMarineHabitat.EastCoast
            ? [NPCID.AnglerFish, NPCID.AnglerFish, NPCID.Squid, NPCID.GreenJellyfish]
            : [NPCID.AnglerFish, NPCID.Squid, NPCID.GreenJellyfish, NPCID.GreenJellyfish];
    }

    private static bool CanSpawnAt(Vector2 center, NPC sample)
    {
        Vector2 halfSize = sample.Size * .5f;
        Point min = (center - halfSize).ToTileCoordinates();
        Point max = (center + halfSize).ToTileCoordinates();
        if (!WorldGen.InWorld(min.X, min.Y, 2) || !WorldGen.InWorld(max.X, max.Y, 2))
            return false;

        foreach (Player other in Main.ActivePlayers)
        {
            Vector2 delta = center - other.Center;
            if (!other.dead && Math.Abs(delta.X) < NPC.sWidth * .5f + halfSize.X + 32f &&
                Math.Abs(delta.Y) < NPC.sHeight * .5f + halfSize.Y + 32f)
                return false;
        }

        for (int x = min.X; x <= max.X; x++)
        for (int y = min.Y; y <= max.Y; y++)
        {
            Tile tile = Main.tile[x, y];
            if (tile.WallType != WallID.None || !OlympusMarineEcology.IsWater(tile) || WorldGen.SolidOrSlopedTile(x, y))
                return false;
        }
        return true;
    }

    private static bool Spawn(Player player, Vector2 center, NPC sample)
    {
        int index = NPC.NewNPC(Entity.GetSource_NaturalSpawn(), (int)center.X,
            (int)(center.Y + sample.height * .5f), sample.type, Target: player.whoAmI);
        if (index >= Main.maxNPCs) return false;

        NPC npc = Main.npc[index];
        npc.direction = npc.spriteDirection = Math.Sign(player.Center.X - center.X);
        npc.velocity.X = npc.direction * 1.4f;
        if (Main.netMode == NetmodeID.Server) NetMessage.SendData(MessageID.SyncNPC, number: index);
        return true;
    }
}

internal sealed class OlympusMarineMaterialDrops : GlobalNPC
{
    private const int MaterialRetentionDenominator = 10;
    private bool _marineSpawn;

    public override bool InstancePerEntity => true;

    public override bool AppliesToEntity(NPC entity, bool lateInstantiation) => MaterialDrop(entity) != ItemID.None;

    public override void OnSpawn(NPC npc, IEntitySource source)
    {
        Point tile = npc.Bottom.ToTileCoordinates();
        OlympusMarineHabitat habitat = OlympusMarineWildlife.HabitatAt(tile.X);
        _marineSpawn = source is EntitySource_SpawnNPC && habitat != OlympusMarineHabitat.Outside &&
            tile.Y >= OlympusMarineWildlife.Waterline(habitat);
    }

    public override bool PreKill(NPC npc)
    {
        if (_marineSpawn && !Main.rand.NextBool(MaterialRetentionDenominator))
        {
            int material = MaterialDrop(npc);
            if (material != ItemID.None) NPCLoader.blockLoot.Add(material);
        }
        return true;
    }

    private static int MaterialDrop(NPC npc) => npc.type switch
    {
        NPCID.PinkJellyfish or NPCID.BlueJellyfish or NPCID.GreenJellyfish => ItemID.Glowstick,
        NPCID.SeaSnail => ItemID.PurpleMucos,
        NPCID.Squid => ItemID.BlackInk,
        NPCID.Shark => ItemID.SharkFin,
        _ => npc.ModNPC is OlympusDarkSeaShark ? ItemID.SharkFin : ItemID.None
    };
}
