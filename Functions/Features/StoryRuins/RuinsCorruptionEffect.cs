using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Content.Tiles.Building.StoryRuins;

public sealed class RuinsCorruptionEffect : ModSystem
{
    private static Asset<Effect> _asset;
    public override void Unload() => _asset = null;

    internal static void Draw()
    {
        if (Main.dedServ || Main.gameMenu) return;
        // Avoid loading the effect or opening a batch when no polluted structure is on screen.
        bool started = false;
        try
        {
            foreach (RuinsSiteId id in RuinsBuildingShared.RestorationSites)
            {
                if (!RuinsRestorationWorldSystem.TryGetSite(id, out RuinsSiteState site)) continue;
                float opacity = CorruptionAmount(site);
                if (opacity <= 0) continue;
                RuinsSiteInfo info = RuinsBuildingShared.GetInfo(id);
                Rectangle bounds = RuinsBuildingShared.GetWorldBounds(site.TopLeft, info);
                Vector2 offset = RuinsCoordinates.WorldToScreen(Vector2.Zero, Main.screenPosition);
                Rectangle cloud = new((int)(bounds.X + offset.X) - 96, (int)(bounds.Y + offset.Y) - 140, bounds.Width + 192, bounds.Height + 172);
                if (!cloud.Intersects(new Rectangle(-200, -200, Main.screenWidth + 400, Main.screenHeight + 400))) continue;
                _asset ??= ModContent.Request<Effect>("Luxcinder/Assets/Shaders/RuinsCorruption", AssetRequestMode.ImmediateLoad);
                Effect effect = _asset.Value;
                if (!started)
                {
                    Main.spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, SamplerState.PointClamp,
                        DepthStencilState.None, RasterizerState.CullNone, effect, Main.GameViewMatrix.TransformationMatrix);
                    started = true;
                    var viewport = Main.instance.GraphicsDevice.Viewport;
                    Matrix projection = Matrix.CreateOrthographicOffCenter(0, viewport.Width, viewport.Height, 0, 0, 1);
                    effect.Parameters["MatrixTransform"].SetValue(Main.GameViewMatrix.TransformationMatrix * projection);
                }
                Texture2D texture = ModContent.Request<Texture2D>(TileLoader.GetTile(info.TileType).Texture).Value;
                effect.Parameters["uBuilding"].SetValue(new Vector4(bounds.X + offset.X, bounds.Y + offset.Y, bounds.Width, bounds.Height));
                effect.Parameters["uAtlasSize"].SetValue(texture.Size());
                effect.Parameters["uTileCount"].SetValue(new Vector2(info.Width, info.Height));
                effect.Parameters["uTime"].SetValue(Main.GlobalTimeWrappedHourly);
                effect.Parameters["uOpacity"].SetValue(1f);
                effect.Parameters["uRepairProgress"].SetValue(site.Phase == RuinsRestorationPhase.Restoring
                    ? MathHelper.Clamp(site.Timer / (float)RuinsRestorationWorldSystem.BuildingRevealTicks, 0, 1) : -1f);
                effect.Parameters["uRepairOrigin"].SetValue(site.RepairOrigin - new Vector2(bounds.X, bounds.Y));
                effect.Parameters["uSeed"].SetValue((int)id * 17.3f);
                Main.spriteBatch.Draw(texture, cloud, Color.White);
            }
        }
        finally
        {
            if (started) Main.spriteBatch.End();
        }
    }

    internal static float CorruptionAmount(RuinsSiteState site)
    {
        if (site.Phase == RuinsRestorationPhase.Locked) return 1;
        if (site.Phase != RuinsRestorationPhase.Restoring) return 0;
        return 1 - MathHelper.SmoothStep(0, 1, MathHelper.Clamp(site.Timer / (float)RuinsRestorationWorldSystem.BuildingRevealTicks, 0, 1));
    }
}
