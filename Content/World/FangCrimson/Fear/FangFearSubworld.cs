/*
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

    // SubworldLibrary 会先执行 WorldGen.clearWorld，再调用这里的生成 Pass。
    // 恐惧世界地形在生成后不可改动（挖掘/放置/爆炸均被禁），因此把首次生成的
    // 整片区域连同 TileFrame 结果缓存为快照；再次进入时直接回写，跳过整段
    // CourseTileAt 计算与逐格 TileFrame。
    private const int RegionLeft = FangPursuitRules.ShaftLeft - 12;
    private const int RegionTop = 80;
    private const int RegionWidth = FangPursuitRules.ShaftWidth + 24;
    private const int RegionHeight = FangPursuitRules.WorldHeight - 160;

    private struct TileSnapshot
    {
        public ushort TileType, WallType;
        public short TileFrameX, TileFrameY;
        public byte TileColor, WallColor;
        public SlopeType Slope;
        public bool HasTile, IsHalfBlock;
    }

    private static TileSnapshot[] template;

    internal static void ResetTemplate() => template = null;

    internal static void Generate()
    {
        Main.spawnTileX = FangPursuitRules.WorldWidth / 2;
        Main.spawnTileY = FangPursuitRules.StartY;
        Main.worldSurface = 100;
        Main.rockLayer = 140;
        Main.dayTime = false;
        Main.time = 16200;
        Main.raining = false;
        template ??= BuildTemplate();
        RestoreTemplate(template);
    }

    private static TileSnapshot[] BuildTemplate()
    {
        int left = FangPursuitRules.ShaftLeft, right = left + FangPursuitRules.ShaftWidth;
        for (int x = left - 12; x < right + 12; x++)
            for (int y = RegionTop; y < RegionTop + RegionHeight; y++)
            {
                Tile tile = Main.tile[x, y];
                int localX = x - left;
                int bandY = y % FangPursuitRules.RecenterTiles;
                tile.WallType = (localX * 2 + bandY / 6) % 23 < 6 ? WallID.Flesh : WallID.CrimstoneUnsafe;
                tile.WallColor = PaintID.DeepRedPaint;
                FangFearTerrainTile material = FangFearTerrain.CourseTileAt(localX, y);
                if (material == FangFearTerrainTile.Air) continue;
                tile.HasTile = true;
                tile.TileType = material == FangFearTerrainTile.Flesh ? TileID.FleshBlock : TileID.Crimstone;
                tile.TileColor = material == FangFearTerrainTile.Flesh ? PaintID.DeepRedPaint : PaintID.None;
            }
        for (int x = left - 1; x <= right; x++)
            for (int y = 81; y <= FangPursuitRules.WorldHeight - 96; y++)
                if (Main.tile[x, y].HasTile) WorldGen.TileFrame(x, y, true);

        var snapshot = new TileSnapshot[RegionWidth * RegionHeight];
        int index = 0;
        for (int x = RegionLeft; x < RegionLeft + RegionWidth; x++)
            for (int y = RegionTop; y < RegionTop + RegionHeight; y++, index++)
            {
                Tile tile = Main.tile[x, y];
                snapshot[index] = new TileSnapshot
                {
                    HasTile = tile.HasTile, TileType = tile.TileType, TileColor = tile.TileColor,
                    TileFrameX = tile.TileFrameX, TileFrameY = tile.TileFrameY,
                    Slope = tile.Slope, IsHalfBlock = tile.IsHalfBlock,
                    WallType = tile.WallType, WallColor = tile.WallColor
                };
            }
        return snapshot;
    }

    private static void RestoreTemplate(TileSnapshot[] snapshot)
    {
        int index = 0;
        for (int x = RegionLeft; x < RegionLeft + RegionWidth; x++)
            for (int y = RegionTop; y < RegionTop + RegionHeight; y++, index++)
            {
                TileSnapshot state = snapshot[index];
                Tile tile = Main.tile[x, y];
                tile.HasTile = state.HasTile;
                tile.TileType = state.TileType;
                tile.TileColor = state.TileColor;
                tile.TileFrameX = state.TileFrameX;
                tile.TileFrameY = state.TileFrameY;
                tile.Slope = state.Slope;
                tile.IsHalfBlock = state.IsHalfBlock;
                tile.WallType = state.WallType;
                tile.WallColor = state.WallColor;
            }
    }
}
*/
