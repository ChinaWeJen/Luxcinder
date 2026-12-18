using Terraria.GameContent;
using Terraria.ModLoader;

namespace Luxcinder.Content.World.WholeBuildings;

public sealed class WholeBuildingRuler : ModItem
{
    public override string Texture => $"Terraria/Images/Item_{ItemID.Ruler}";

    public override void SetDefaults()
    {
        Item.width = 26;
        Item.height = 26;
        Item.useStyle = ItemUseStyleID.HoldUp;
        Item.useTime = 15;
        Item.useAnimation = 15;
        Item.UseSound = SoundID.MenuTick;
        Item.rare = ItemRarityID.White;
        Item.value = Item.sellPrice(silver: 10);
    }

    public override bool AltFunctionUse(Player player) => true;

    public override bool? UseItem(Player player)
    {
        if (player.whoAmI != Main.myPlayer || Main.dedServ)
            return null;

        WholeBuildingSelection selection = player.GetModPlayer<WholeBuildingSelection>();
        if (player.altFunctionUse == 2)
        {
            selection.FirstCorner = null;
            return true;
        }

        Point cursor = Main.MouseWorld.ToTileCoordinates();
        if (!WorldGen.InWorld(cursor.X, cursor.Y, WholeBuilding.WorldMargin))
            return false;

        if (selection.FirstCorner is Point first)
        {
            GetInstance<WholeBuildingSystem>().Activate(player, first, cursor);
            selection.FirstCorner = null;
        }
        else
        {
            selection.FirstCorner = cursor;
            WholeBuildingSystem.Notify(player, "FirstCorner");
        }

        return true;
    }
}

internal sealed class WholeBuildingSelection : ModPlayer
{
    internal Point? FirstCorner;

    public override void OnEnterWorld() => FirstCorner = null;
}

internal sealed class WholeBuildingSelectionOverlay : ModSystem
{
    public override void PostDrawTiles()
    {
        if (Main.dedServ || Main.LocalPlayer.HeldItem.type != ItemType<WholeBuildingRuler>() ||
            Main.LocalPlayer.GetModPlayer<WholeBuildingSelection>().FirstCorner is not Point first)
            return;

        Rectangle area = WholeBuildingSystem.MakeArea(first, Main.MouseWorld.ToTileCoordinates());
        Color color = WholeBuildingSystem.FitsSelection(area) ? Color.Aquamarine : Color.OrangeRed;
        Vector2 point = area.Location.ToVector2() * 16f - Main.screenPosition;
        Rectangle box = new((int)point.X, (int)point.Y, area.Width * 16, area.Height * 16);
        Rectangle pixel = new(0, 0, 1, 1);
        SpriteBatch batch = Main.spriteBatch;
        Texture2D texture = TextureAssets.MagicPixel.Value;
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
            DepthStencilState.None, RasterizerState.CullNone, null, Main.GameViewMatrix.TransformationMatrix);
        batch.Draw(texture, box, pixel, color * .10f);
        batch.Draw(texture, new Rectangle(box.Left, box.Top, box.Width, 2), pixel, color);
        batch.Draw(texture, new Rectangle(box.Left, box.Bottom - 2, box.Width, 2), pixel, color);
        batch.Draw(texture, new Rectangle(box.Left, box.Top, 2, box.Height), pixel, color);
        batch.Draw(texture, new Rectangle(box.Right - 2, box.Top, 2, box.Height), pixel, color);
        batch.End();
    }
}
