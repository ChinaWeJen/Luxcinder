using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent.Generation;
using Terraria.ID;
using Terraria.IO;
using Terraria.ModLoader;
using Terraria.WorldBuilding;

namespace Luxcinder.Content.Tiles.Building.StoryRuins;

public sealed class StoryRuinsGenerationSystem : ModSystem
{
    public override void ModifyWorldGenTasks(List<GenPass> tasks, ref double totalWeight)
        => tasks.Add(new PassLegacy("Luxcinder_StoryRuins", Generate));

    private void Generate(GenerationProgress progress, GameConfiguration configuration)
    {
        progress.Message = Terraria.Localization.Language.GetTextValue("Mods.Luxcinder.Debug.RuinsBuildingPlacer.Generating");
        foreach (RuinsSiteId id in Enum.GetValues<RuinsSiteId>())
        {
            // Olympus Range places authored sites before this fallback pass.
            if (RuinsRestorationWorldSystem.TryGetSite(id, out _)) continue;
            if (id == RuinsSiteId.SpeechlessSeaRuins)
            {
                Mod.Logger.Warn("Could not generate SpeechlessSeaRuins on the Olympus sanctuary island; underground fallback is disabled for this site.");
                continue;
            }
            bool placed = false;
            for (int attempt = 0; attempt < 3000 && !placed; attempt++)
            {
                int x = WorldGen.genRand.Next(180, Main.maxTilesX - 180);
                int y = WorldGen.genRand.Next((int)Main.worldSurface + 45, (int)Main.rockLayer + 180);
                placed = TryPlace(id, new Point(x, y));
            }
            if (!placed) Mod.Logger.Warn($"Could not generate story ruin {id}: no safe terrain found.");
        }
    }

    private static bool TryPlace(RuinsSiteId id, Point topLeft)
    {
        RuinsSiteInfo info = RuinsBuildingShared.GetInfo(id);
        Rectangle bounds = new(topLeft.X - 2, topLeft.Y - 2, info.Width + 4, info.Height + 5);
        if (!WorldGen.InWorld(bounds.Right, bounds.Bottom, 20) || !GenVars.structures.CanPlace(bounds)) return false;
        int solid = 0;
        for (int x = bounds.Left; x < bounds.Right; x++)
            for (int y = bounds.Top; y < bounds.Bottom; y++)
            {
                Tile tile = Main.tile[x, y];
                if (tile.LiquidAmount > 0 || (tile.HasTile &&
                    (Main.tileFrameImportant[tile.TileType] || tile.TileType == TileID.LihzahrdBrick ||
                     tile.TileType == TileID.BlueDungeonBrick || tile.TileType == TileID.GreenDungeonBrick || tile.TileType == TileID.PinkDungeonBrick))) return false;
                if (tile.HasTile && Main.tileSolid[tile.TileType]) solid++;
            }
        if (solid < bounds.Width * bounds.Height / 2) return false;
        for (int x = bounds.Left; x < bounds.Right; x++)
            for (int y = bounds.Top; y < topLeft.Y + info.Height; y++)
                WorldGen.KillTile(x, y, noItem: true);
        for (int x = bounds.Left; x < bounds.Right; x++)
        {
            Tile floor = Main.tile[x, topLeft.Y + info.Height];
            floor.ClearTile(); floor.HasTile = true; floor.TileType = TileID.StoneSlab;
        }
        if (!RuinsBuildingPlacement.TryPlacePreparedSite(id, topLeft)) return false;
        GenVars.structures.AddProtectedStructure(bounds);
        return true;
    }
}
