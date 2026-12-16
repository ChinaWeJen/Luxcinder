using System;
using Luxcinder.Common.Graphics;
using Luxcinder.Content.World.FangCrimson;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;

namespace Luxcinder.Common.Systems;

[Autoload(Side = ModSide.Client)]
public sealed class FangArenaCanopySystem : ModSystem
{
    // Coordinates are local to the reserved canopy pocket, in tiles.
    private static readonly Vector2 Hub = new(24, 6);
    private static readonly Vector2[] Anchors = {
        new(0, 3), new(8, 0), new(20, 0), new(34, 0), new(46, 1),
        new(52, 5), new(47, 11), new(34, 13), new(17, 14), new(5, 10)
    };

    private static StaticWorldLayer _layer;
    private static Rectangle _layerBounds;
    private static bool _layerMirrored;

    public override void PostDrawTiles()
    {
        if (!FangArenaSystem.HasArena || Main.gameMenu) return;
        Rectangle arena = FangArenaSystem.ArenaBounds, area = FangArenaLayout.CanopyWebArea;
        int x = FangArenaSystem.Mirrored ? arena.Right - (area.Right - FangArenaLayout.Arena.Left) :
            arena.Left + area.Left - FangArenaLayout.Arena.Left;
        int y = arena.Top + area.Top - FangArenaLayout.Arena.Top;
        var bounds = new Rectangle(x * 16, y * 16, area.Width * 16, area.Height * 16);
        Rectangle screen = new((int)Main.screenPosition.X - Main.screenWidth / 2,
            (int)Main.screenPosition.Y - Main.screenHeight / 2, Main.screenWidth * 2, Main.screenHeight * 2);
        if (!screen.Intersects(bounds)) return;
        // Old cavities and player-built solid terrain can cover the dedicated web pocket.
        if (Collision.SolidCollision(new Vector2(bounds.X + 2, bounds.Y + 2), bounds.Width - 4, bounds.Height - 4))
            return;
        for (int row = y; row < y + area.Height; row++)
            for (int col = x; col < x + area.Width; col++)
            {
                Tile tile = Main.tile[col, row];
                if (tile.HasTile && Main.tileSolidTop[tile.TileType]) return;
            }

        Color light = Lighting.GetColor(x + area.Width / 2, y + 8);
        float brightness = Math.Clamp(Math.Max(light.R, Math.Max(light.G, light.B)) / 255f + .24f, .3f, .8f);
        Color silk = new Color(189, 160, 153) * brightness;

        if (_layer is null || _layerBounds != bounds || _layerMirrored != FangArenaSystem.Mirrored)
        {
            _layer?.Release();
            _layer = new StaticWorldLayer(bounds);
            _layerBounds = bounds;
            _layerMirrored = FangArenaSystem.Mirrored;
        }

        // 静态蛛网：几何不变，只随光照亮度缓慢变化；缓存后每帧 1 个 draw。
        int stateKey = (int)(brightness * 64f) | (FangArenaSystem.Mirrored ? 1 << 20 : 0);
        _layer.Prepare(Main.instance.GraphicsDevice, stateKey, batch => DrawCanopy(batch, bounds, silk), 0.5f);
        _layer.Draw(SamplerState.PointClamp);
    }

    private static void DrawCanopy(SpriteBatch batch, Rectangle bounds, Color silk)
    {
        Vector2 worldHub = WorldPoint(bounds, Hub);
        for (int i = 0; i < Anchors.Length; i++)
        {
            Vector2 a = WorldPoint(bounds, Anchors[i]);
            Vector2 b = WorldPoint(bounds, Anchors[(i + 1) % Anchors.Length]);
            Strand(batch, worldHub, a, 4f, silk, 2f);
            for (int ring = 1; ring <= 5; ring++)
            {
                if ((i == 6 && ring >= 4) || (i == 9 && ring == 5)) continue;
                float distance = .13f + ring * .145f;
                Strand(batch, Vector2.Lerp(worldHub, a, distance), Vector2.Lerp(worldHub, b, distance),
                    4f + ring * 1.7f, silk * (.82f - ring * .035f), 1.45f);
            }
        }
    }

    private static Vector2 WorldPoint(Rectangle bounds, Vector2 point)
    {
        if (FangArenaSystem.Mirrored) point.X = FangArenaLayout.CanopyWebArea.Width - point.X;
        return new Vector2(bounds.X, bounds.Y) + point * 16f;
    }

    private static void Strand(SpriteBatch batch, Vector2 a, Vector2 b, float sag, Color color, float width)
    {
        Vector2 previous = a;
        for (int i = 1; i <= 8; i++)
        {
            float t = i / 8f;
            Vector2 point = Vector2.Lerp(a, b, t) + new Vector2(0f, sag * 4f * t * (1f - t));
            Vector2 delta = point - previous;
            batch.Draw(TextureAssets.MagicPixel.Value, previous, new Rectangle(0, 0, 1, 1),
                color, MathF.Atan2(delta.Y, delta.X), new Vector2(0f, .5f),
                new Vector2(delta.Length() + .4f, width), SpriteEffects.None, 0f);
            previous = point;
        }
    }
}
