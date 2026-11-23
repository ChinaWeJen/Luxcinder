using Luxcinder.Content.Items.Mission;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.GameContent.Drawing;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace Luxcinder.Content.World.ShimmerSluice;

public sealed class ShimmerSluiceChannel : ModTile
{
    public override string Texture => $"Terraria/Images/Tiles_{TileID.StoneSlab}";

    public override void SetStaticDefaults()
    {
        Main.tileFrameImportant[Type] = true;
        Main.tileLighted[Type] = true;
        Main.tileNoAttach[Type] = true;
        AddMapEntry(new Color(84, 98, 129), Language.GetText("Mods.Luxcinder.ShimmerSluice.ChannelName"));
    }

    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        r = 0.16f;
        g = 0.24f;
        b = 0.36f;
    }

    public override bool PreDraw(int i, int j, SpriteBatch spriteBatch)
    {
        if (TileDrawing.IsVisible(Main.tile[i, j]))
            Main.instance.TilesRenderer.AddSpecialPoint(i, j, TileDrawing.TileCounterType.CustomNonSolid);
        return false;
    }

    public override void SpecialDraw(int i, int j, SpriteBatch spriteBatch)
    {
        int direction = Main.tile[i, j].TileFrameX == 0 ? 1 : -1;
        Point position = (new Vector2(i * 16, j * 16) - Main.screenPosition).ToPoint();
        int incoming = EndHeight(-direction);
        int outgoing = EndHeight(direction);
        Color light = Lighting.GetColor(i, j);
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        for (int x = 0; x < 16; x += 2)
        {
            int along = direction > 0 ? x : 14 - x;
            int y = position.Y + (int)MathHelper.Lerp(incoming, outgoing, (along + 1) / 16f);
            int phase = (i * 16 * direction + along - (int)(Main.GlobalTimeWrappedHourly * 21f)) & 31;
            spriteBatch.Draw(pixel, new Rectangle(position.X + x, y, 2, 7), light.MultiplyRGB(new Color(85, 91, 105)));
            spriteBatch.Draw(pixel, new Rectangle(position.X + x, y + 1, 2, 2), new Color(54, 60, 103));
            if (phase < 8)
                spriteBatch.Draw(pixel, new Rectangle(position.X + x, y + 1, 2, 1),
                    Color.Lerp(new Color(127, 116, 216), new Color(191, 236, 255), phase / 7f));
        }

        int EndHeight(int side)
        {
            if (Main.tile[i + side, j - 1].HasTile && Main.tile[i + side, j - 1].TileType == Type)
                return 0;
            if (Main.tile[i + side, j + 1].HasTile && Main.tile[i + side, j + 1].TileType == Type)
                return 16;
            return 8;
        }
    }

    public override void MouseOver(int i, int j)
    {
        Player player = Main.LocalPlayer;
        player.cursorItemIconEnabled = true;
        player.cursorItemIconID = -1;
        player.cursorItemIconText = Language.GetTextValue(player.HasItem(ModContent.ItemType<Lostancientpendant>())
            ? "Mods.Luxcinder.ShimmerSluice.PendantHint"
            : "Mods.Luxcinder.ShimmerSluice.ChannelHint");
    }
}
