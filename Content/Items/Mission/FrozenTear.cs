using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.Mission;

public sealed class FrozenTear : ModItem
{
    public override string Texture => $"Terraria/Images/Item_{ItemID.FrostCore}";

    public override void SetDefaults()
    {
        Item.width = 26;
        Item.height = 30;
        Item.maxStack = 1;
        Item.rare = ItemRarityID.Quest;
        Item.questItem = true;
        Item.value = 0;
    }

    public override void PostUpdate()
        => Lighting.AddLight(Item.Center, 0.15f, 0.45f, 0.65f);
}
