using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.Enums;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ObjectData;
using Luxcinder.Core;

namespace Luxcinder.Content.Tiles.Building.AncientDeepLightPortal
{
    public class AncientDeepLightPortal : ModTile
    {
        public override void SetStaticDefaults()
        {
            Main.tileFrameImportant[Type] = true;
            Main.tileNoAttach[Type] = true;
            Main.tileLavaDeath[Type] = false;
            Main.tileSolid[Type] = false;
            Main.tileSolidTop[Type] = false;
            Main.tileBlockLight[Type] = false;
            TileID.Sets.PreventsTileRemovalIfOnTopOfIt[Type] = true;

            TileObjectData.newTile.CopyFrom(TileObjectData.Style3x3);
            TileObjectData.newTile.Width = AncientDeepLightPortalShared.Width;
            TileObjectData.newTile.Height = AncientDeepLightPortalShared.Height;

            TileObjectData.newTile.CoordinateHeights = new int[AncientDeepLightPortalShared.Height];
            for (int i = 0; i < AncientDeepLightPortalShared.Height; i++)
                TileObjectData.newTile.CoordinateHeights[i] = 16;

            TileObjectData.newTile.CoordinateWidth = 16;
            TileObjectData.newTile.CoordinatePadding = 2;
            TileObjectData.newTile.Origin = new Point16(AncientDeepLightPortalShared.OriginX, AncientDeepLightPortalShared.OriginY);
            TileObjectData.newTile.AnchorBottom = new AnchorData(
                AnchorType.SolidTile | AnchorType.SolidWithTop | AnchorType.SolidSide,
                AncientDeepLightPortalShared.Width,
                0
            );

            TileObjectData.addTile(Type);
            AddMapEntry(new Color(150, 150, 150), CreateMapEntryName());
            LuxUnbreakableBuilding.Mark(this);
        }


        public override bool PreDraw(int i, int j, SpriteBatch spriteBatch)
        {
            Tile tile = Main.tile[i, j];

            spriteBatch.End();
            spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, SamplerState.LinearClamp, DepthStencilState.Default, RasterizerState.CullNone, null, Main.GameViewMatrix.ZoomMatrix);

            var portalTexture = ModContent.Request<Texture2D>("Luxcinder/Assets/Textures/Tiles/AncientPortalWorld").Value;
            var tileTexture = ModContent.Request<Texture2D>(Texture).Value;

            var vp = Main.graphics.GraphicsDevice.Viewport;
            Matrix projection = Matrix.CreateOrthographicOffCenter(0, vp.Width, vp.Height, 0, 0, -1);
            Luxcinder.AncientPortalShader.Parameters["MatrixTransform"].SetValue(Main.GameViewMatrix.ZoomMatrix * projection);

            Main.graphics.GraphicsDevice.Textures[1] = portalTexture;
            Luxcinder.AncientPortalShader.CurrentTechnique.Passes[0].Apply();

            Vector2 offScreen = Main.drawToScreen ? Vector2.Zero : new Vector2(Main.offScreenRange);
            Vector2 drawPos = new Vector2(i * 16, j * 16) - Main.screenPosition + offScreen;
            Rectangle sourceRect = new Rectangle(tile.TileFrameX, tile.TileFrameY, 16, 16);
            Color lightColor = Lighting.GetColor(i, j);
            spriteBatch.Draw(tileTexture, drawPos, sourceRect, lightColor);

            spriteBatch.End();
            spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, DepthStencilState.Default, RasterizerState.CullNone, null, Main.GameViewMatrix.TransformationMatrix);
            return false;
        }
        public override void NumDust(int i, int j, bool fail, ref int num) => num = fail ? 1 : 3;

    }
}
