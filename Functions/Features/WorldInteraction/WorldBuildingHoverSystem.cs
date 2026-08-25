#nullable enable
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;

namespace Luxcinder.Functions.Features.WorldInteraction;

public sealed class WorldBuildingHoverSystem : ModSystem
{
    private static WorldBuildingInteractionDefinition? _activeDefinition;
    private static Point _activeTopLeft;
    private static float _hoverSeconds;
    private static float _highlightAlpha;

    public override void PostUpdateEverything()
    {
        if (Main.dedServ || Main.gameMenu || Main.LocalPlayer is not { active: true } player)
        {
            ResetTarget();
            return;
        }

        Point mouseTile = Main.MouseWorld.ToTileCoordinates();
        if (!WorldGen.InWorld(mouseTile.X, mouseTile.Y, 1))
        {
            ResetTarget();
            return;
        }

        Tile tile = Main.tile[mouseTile.X, mouseTile.Y];
        if (tile is not { HasTile: true } ||
            !WorldBuildingInteractionRegistry.TryGet(tile.TileType, out WorldBuildingInteractionDefinition definition))
        {
            ResetTarget();
            return;
        }

        Point? resolved = definition.ResolveTopLeft(mouseTile.X, mouseTile.Y);
        if (!resolved.HasValue)
        {
            ResetTarget();
            return;
        }

        Point topLeft = resolved.Value;
        Rectangle bounds = definition.GetWorldBounds(topLeft);
        if (!bounds.Contains(Main.MouseWorld.ToPoint()) || DistanceToBounds(bounds, player.Center) > definition.InteractionRangePixels)
        {
            ResetTarget();
            return;
        }

        if (!ReferenceEquals(_activeDefinition, definition) || _activeTopLeft != topLeft)
        {
            _activeDefinition = definition;
            _activeTopLeft = topLeft;
            _hoverSeconds = 0f;
        }

        _hoverSeconds += 1f / 60f;
        float targetAlpha = _hoverSeconds >= definition.HoverDelaySeconds ? definition.HighlightStrength : 0f;
        _highlightAlpha = MathHelper.Lerp(_highlightAlpha, targetAlpha, 0.12f);
    }

    public override void PostDrawTiles()
    {
        if (Main.dedServ || _activeDefinition == null || _highlightAlpha <= 0.002f)
            return;

        WorldBuildingInteractionDefinition definition = _activeDefinition;
        Point topLeft = _activeTopLeft;
        if (!WorldGen.InWorld(topLeft.X, topLeft.Y, 1))
            return;

        Main.spriteBatch.Begin(
            SpriteSortMode.Deferred,
            BlendState.Additive,
            Main.DefaultSamplerState,
            DepthStencilState.None,
            RasterizerState.CullNone,
            null,
            Main.GameViewMatrix.TransformationMatrix);

        try
        {
            for (int y = 0; y < definition.HeightTiles; y++)
            {
                for (int x = 0; x < definition.WidthTiles; x++)
                {
                    int tileX = topLeft.X + x;
                    int tileY = topLeft.Y + y;
                    if (!WorldGen.InWorld(tileX, tileY, 1))
                        continue;

                    Tile tile = Main.tile[tileX, tileY];
                    if (tile is not { HasTile: true } || tile.TileType != definition.TileType)
                        continue;

                    Texture2D texture = TextureAssets.Tile[definition.TileType].Value;
                    Rectangle source = new(tile.TileFrameX, tile.TileFrameY, 16, 16);
                    Vector2 position = new Vector2(tileX * 16f, tileY * 16f) - Main.screenPosition;
                    if (!Main.drawToScreen)
                        position += new Vector2(Main.offScreenRange);

                    Main.spriteBatch.Draw(texture, position, source, Color.White * _highlightAlpha);
                }
            }
        }
        finally
        {
            Main.spriteBatch.End();
        }
    }

    public override void Unload()
    {
        ResetTarget();
        WorldBuildingInteractionRegistry.Clear();
    }

    private static void ResetTarget()
    {
        _activeDefinition = null;
        _hoverSeconds = 0f;
        _highlightAlpha = MathHelper.Lerp(_highlightAlpha, 0f, 0.18f);
        if (_highlightAlpha <= 0.002f)
            _highlightAlpha = 0f;
    }

    private static float DistanceToBounds(Rectangle bounds, Vector2 point)
    {
        float x = MathHelper.Clamp(point.X, bounds.Left, bounds.Right);
        float y = MathHelper.Clamp(point.Y, bounds.Top, bounds.Bottom);
        return Vector2.Distance(point, new Vector2(x, y));
    }
}
