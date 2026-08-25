using Luxcinder.Functions.UI.Runtime;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.Debug.Dialogue;

/// <summary>
/// Opens the portable dialogue debugging panel.
/// </summary>
public sealed class DialogueScriptDebugger : ModItem
{
    public override string Texture => "Terraria/Images/Item_" + ItemID.CopperAxe;

    public override void SetDefaults()
    {
        Item.width = 24;
        Item.height = 24;
        Item.maxStack = 1;
        Item.rare = ItemRarityID.Expert;
        Item.useStyle = ItemUseStyleID.HoldUp;
        Item.useTime = 12;
        Item.useAnimation = 12;
        Item.UseSound = SoundID.MenuOpen;
    }

    public override bool? UseItem(Player player)
    {
        if (player.whoAmI != Main.myPlayer)
            return false;

        LuxUIManagerSystem.Toggle<DebugDialogueLayer>();
        return true;
    }
}
