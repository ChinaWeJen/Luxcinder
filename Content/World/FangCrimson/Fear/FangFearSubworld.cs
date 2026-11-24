using System.Collections.Generic;
using Microsoft.Xna.Framework;
using SubworldLibrary;
using Terraria;
using Terraria.GameContent.Generation;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.WorldBuilding;
using Luxcinder.Content.NPCs.Bosses;

namespace Luxcinder.Content.World.FangCrimson.Fear;

public sealed class FangFearSubworld : StarflightSubworld
{
    internal override Color StarflightColor => new(206, 92, 116);
    private const string TransferKey = "Luxcinder.FangFear.Session.v1";
    public override bool IsLoadingEnabled(Mod mod) => BossContentAvailability.FleshSacrificedFang;
    public override int Width => FangPursuitRules.WorldWidth;
    public override int Height => FangPursuitRules.WorldHeight;
    public override bool ShouldSave => false;
    public override bool NoPlayerSaving => false;
    public override bool NormalUpdates => false;
    public override List<GenPass> Tasks => new() { new PassLegacy("Luxcinder_FangFear", (progress, _) => Generate()) };
    public override void CopyMainWorldData()
    {
        if (FangFearSystem.Session?.Valid == true)
            SubworldSystem.CopyWorldData(TransferKey, FangFearSystem.Session.Save());
    }
    public override void ReadCopiedMainWorldData()
    {
        if (SubworldSystem.Current is not FangFearSubworld) return;
        try { FangFearSystem.SetSession(FangFearSession.Load(SubworldSystem.ReadCopiedWorldData<TagCompound>(TransferKey))); }
        catch (System.Collections.Generic.KeyNotFoundException) { FangFearSystem.SetSession(null); }
    }
    public override void CopySubworldData() => CopyMainWorldData();
    public override void OnEnter() { SubworldSystem.hideUnderworld = true; }
    public override void OnLoad() => FangFearSystem.OnFearWorldLoaded();
    public override void OnExit() => FangFearSystem.PreparePlayerReturn();

    internal static void Generate()
    {
        Main.spawnTileX = FangPursuitRules.WorldWidth / 2;
        Main.spawnTileY = FangPursuitRules.StartY;
        Main.worldSurface = 100;
        Main.rockLayer = 140;
        Main.dayTime = false;
        Main.time = 16200;
        Main.raining = false;
        int left = FangPursuitRules.ShaftLeft, right = left + FangPursuitRules.ShaftWidth;
        for (int x = left - 12; x < right + 12; x++)
            for (int y = 80; y < FangPursuitRules.WorldHeight - 80; y++)
            {
                Tile tile = Main.tile[x, y];
                tile.ClearEverything();
                int localX = x - left;
                int bandY = y % FangPursuitRules.RecenterTiles;
                tile.WallType = (localX * 2 + bandY / 6) % 23 < 6 ? WallID.Flesh : WallID.CrimstoneUnsafe;
                tile.WallColor = PaintID.DeepRedPaint;
                FangFearTerrainTile material = y >= FangPursuitRules.WorldHeight - 96
                    ? FangFearTerrainTile.Rib : FangFearTerrain.TileAt(localX, y);
                if (material == FangFearTerrainTile.Air) continue;
                tile.HasTile = true;
                tile.TileType = material == FangFearTerrainTile.Flesh ? TileID.FleshBlock : TileID.Crimstone;
                tile.TileColor = material == FangFearTerrainTile.Flesh ? PaintID.DeepRedPaint : PaintID.None;
            }
        for (int x = left - 1; x <= right; x++)
            for (int y = 81; y <= FangPursuitRules.WorldHeight - 96; y++)
                if (Main.tile[x, y].HasTile) WorldGen.TileFrame(x, y, true);
    }
}
