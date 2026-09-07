using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.Mission.One;

public sealed class UnfinishedFairyTale : ModItem
{
    public override string Texture => "Luxcinder/Content/Items/Mission/One/ScienceTechnologyANDInnovation";

    public override void SetDefaults()
    {
        Item.width = 24;
        Item.height = 24;
        Item.maxStack = 1;
        Item.rare = ItemRarityID.Quest;
    }
}
