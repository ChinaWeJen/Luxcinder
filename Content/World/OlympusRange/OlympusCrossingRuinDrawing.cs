using System.Reflection;
using Luxcinder.Content.World.WholeBuildings;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.GameContent.Drawing;
using Terraria.ModLoader;

namespace Luxcinder.Content.World.OlympusRange;

[Autoload(Side = ModSide.Client)]
internal sealed class OlympusCrossingRuinDrawing : ModSystem
{
    private delegate void NativeTileDraw(TileDrawing self, TileDrawInfo info, bool solidLayer, int waterStyleOverride,
        Vector2 screenPosition, Vector2 screenOffset, int tileX, int tileY);

    private readonly TileDrawInfo _drawInfo = new();
    private readonly HitTile _worldCracks = new();
    private readonly HitTile.HitTileObject _emptyCrack = new();
    private NativeTileDraw _drawTile;

    public override void Load()
    {
        _drawTile = typeof(TileDrawing).GetMethod("DrawSingleTile", BindingFlags.Instance | BindingFlags.NonPublic)
            .CreateDelegate<NativeTileDraw>();
        On_Main.DrawTileCracks += DrawWorldCracks;
    }

    public override void Unload() => On_Main.DrawTileCracks -= DrawWorldCracks;

    public override void PostDrawTiles()
    {
        WholeBuilding body = OlympusCrossingRuinMotion.Body;
        if (body == null || Main.gameMenu || Main.mapFullscreen || !NearCamera(body.Bounds))
            return;

        BuildingPose pose = OlympusCrossingRuinMotion.Pose;
        Vector2 center = pose.ToWorld(pose.Pivot) - Main.screenPosition;
        Matrix transform = Matrix.CreateTranslation(-pose.Pivot.X, -pose.Pivot.Y, 0f) *
            Matrix.CreateRotationZ(pose.Angle) * Matrix.CreateTranslation(center.X, center.Y, 0f) *
            Main.GameViewMatrix.TransformationMatrix;
        SpriteBatch batch = Main.spriteBatch;
        Rectangle area = body.Bounds;
        bool showInvisible = Main.ShouldShowInvisibleWalls();
        Begin();
        try
        {
            for (int y = area.Top; y < area.Bottom; y++)
            for (int x = area.Left; x < area.Right; x++)
            {
                Tile tile = Main.tile[x, y];
                if (body.OwnsWall(x, y, tile) && (showInvisible || !tile.IsWallInvisible))
                    DrawWall(batch, tile, x, y);
            }
            DrawRuinCracks(batch, body, Main.LocalPlayer.hitTile, 2);
            DrawRuinCracks(batch, body, Main.LocalPlayer.hitReplace, 2);
        }
        finally { batch.End(); }

        Begin();
        Main.tileBatch.Begin(RasterizerState.CullNone, transform);
        try
        {
            TileDrawing renderer = Main.instance.TilesRenderer;
            for (int y = area.Top; y < area.Bottom; y++)
            for (int x = area.Left; x < area.Right; x++)
            {
                Tile tile = Main.tile[x, y];
                if (!body.OwnsBlock(x, y, tile) || (tile.IsTileInvisible && !showInvisible))
                    continue;

                ushort type = tile.TileType;
                if (!TextureAssets.Tile[type].IsLoaded)
                    Main.instance.LoadTiles(type);
                bool solidLayer = TileID.Sets.DrawTileInSolidLayer[type] ?? Main.tileSolid[type];
                _drawTile(renderer, _drawInfo, solidLayer, -1, Vector2.Zero, Vector2.Zero, x, y);
            }

            DrawRuinCracks(batch, body, Main.LocalPlayer.hitTile, 1);
            DrawRuinCracks(batch, body, Main.LocalPlayer.hitReplace, 1);
        }
        finally
        {
            Main.tileBatch.End();
            batch.End();
        }

        void Begin() => batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
            DepthStencilState.None, RasterizerState.CullNone, null, transform);
    }

    private static bool NearCamera(Rectangle area)
    {
        area.Inflate(6, 6);
        Point first = Main.screenPosition.ToTileCoordinates();
        Point last = (Main.screenPosition + new Vector2(Main.screenWidth, Main.screenHeight) / Main.GameViewMatrix.Zoom).ToTileCoordinates();
        return area.Intersects(new Rectangle(first.X, first.Y, last.X - first.X + 1, last.Y - first.Y + 1));
    }

    private static void DrawWall(SpriteBatch batch, Tile tile, int x, int y)
    {
        ushort wall = tile.WallType;
        Main.instance.LoadWall(wall);
        Texture2D texture = Main.instance.TilePaintSystem.TryGetWallAndRequestIfNotReady(wall, tile.WallColor) ??
            TextureAssets.Wall[wall].Value;
        Rectangle frame = new(tile.WallFrameX, tile.WallFrameY + Main.wallFrame[wall] * 180, 32, 32);
        Color tint = tile.IsWallFullbright ? Color.White : Lighting.GetColor(x, y);
        batch.Draw(texture, new Vector2(x * 16f - 8f, y * 16f - 8f), frame, tint, 0f, Vector2.Zero, 1f, SpriteEffects.None, 0f);
    }

    private void DrawWorldCracks(On_Main.orig_DrawTileCracks orig, Main game, int type, HitTile hits)
    {
        if (OlympusCrossingRuinMotion.Body is not WholeBuilding ruin)
        {
            orig(game, type, hits);
            return;
        }

        for (int i = 0; i < hits.data.Length; i++)
        {
            HitTile.HitTileObject hit = hits.data[i];
            _worldCracks.data[i] = hit.type == type && OwnsHit(ruin, hit) ? _emptyCrack : hit;
        }
        orig(game, type, _worldCracks);
    }

    private static void DrawRuinCracks(SpriteBatch batch, WholeBuilding ruin, HitTile hits, int type)
    {
        foreach (HitTile.HitTileObject hit in hits.data)
        {
            if (hit.type != type || hit.damage < 20 || !OwnsHit(ruin, hit))
                continue;
            Rectangle frame = new(hit.crackStyle * 18, Math.Min(3, (hit.damage - 20) / 20) * 18, 16, 16);
            batch.Draw(TextureAssets.TileCrack.Value, new Vector2(hit.X * 16f, hit.Y * 16f), frame,
                Lighting.GetColor(hit.X, hit.Y), 0f, Vector2.Zero, 1f, SpriteEffects.None, 0f);
        }
    }

    private static bool OwnsHit(WholeBuilding ruin, HitTile.HitTileObject hit)
    {
        if (!ruin.Bounds.Contains(hit.X, hit.Y))
            return false;
        Tile tile = Main.tile[hit.X, hit.Y];
        return hit.type == 1 ? ruin.OwnsBlock(hit.X, hit.Y, tile) : ruin.OwnsWall(hit.X, hit.Y, tile);
    }
}

[Autoload(Side = ModSide.Client)]
internal sealed class OlympusCrossingRuinTileDraw : GlobalTile
{
    public override bool PreDraw(int i, int j, int type, SpriteBatch spriteBatch) =>
        OlympusCrossingRuinMotion.Body is not WholeBuilding ruin || !ruin.OwnsBlock(i, j, Main.tile[i, j]);
}

[Autoload(Side = ModSide.Client)]
internal sealed class OlympusCrossingRuinWallDraw : GlobalWall
{
    public override bool PreDraw(int i, int j, int type, SpriteBatch spriteBatch) =>
        OlympusCrossingRuinMotion.Body is not WholeBuilding ruin || !ruin.OwnsWall(i, j, Main.tile[i, j]);
}
