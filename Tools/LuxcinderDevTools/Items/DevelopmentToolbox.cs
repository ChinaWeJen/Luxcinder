using Terraria.ID;
using Terraria.ModLoader;
using LuxcinderDevTools.UI;

namespace LuxcinderDevTools.Items;

public sealed class DevelopmentToolbox : ModItem
{
    private ulong _nextToggle;
    public override string Texture => "Terraria/Images/Item_" + ItemID.Toolbox;
    public override void SetDefaults()
    {
        Item.width = 28; Item.height = 24; Item.maxStack = 1;
        Item.rare = ItemRarityID.Expert;
        Item.useStyle = ItemUseStyleID.HoldUp;
        Item.useTime = Item.useAnimation = 20;
        Item.UseSound = SoundID.MenuOpen;
    }
    public override bool? UseItem(Player player)
    {
        if (player.whoAmI == Main.myPlayer && Main.GameUpdateCount >= _nextToggle)
        {
            _nextToggle = Main.GameUpdateCount + 25;
            DevPanelSystem.Instance?.Toggle();
        }
        return true;
    }
}
