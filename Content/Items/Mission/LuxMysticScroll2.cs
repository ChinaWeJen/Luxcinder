using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.Mission;

public sealed class LuxMysticScroll2 : ModItem
{
    public override void SetDefaults()
    {
        Item.width = 60;
        Item.height = 42;
        Item.maxStack = 1;
        Item.rare = ItemRarityID.White;
        Item.value = Item.buyPrice(silver: 1);
    }

    public override void ModifyTooltips(List<TooltipLine> tooltips)
    {
        tooltips.Add(new TooltipLine(
            Mod,
            "Viewed",
            Language.GetTextValue("Mods.Luxcinder.Items.LuxMysticScroll2.Viewed"))
        {
            OverrideColor = Color.White,
        });
    }
}
