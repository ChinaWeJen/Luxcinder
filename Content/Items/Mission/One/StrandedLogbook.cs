using Microsoft.Xna.Framework;
using Luxcinder.Content.Tiles.Building.StoryRuins;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.Mission.One
{
    public class StrandedLogbook : RuinsQuestBook
    {
        public override void SetDefaults()
        {
            Item.width = 24;
            Item.height = 24;
            Item.maxStack = 1;
            Item.rare = ItemRarityID.Green; // 青色稀有度
        }

        public override void UpdateInventory(Player player)
        {
            base.UpdateInventory(player);
            // 背包内粒子效果
            if (Main.rand.NextBool(15))
            {
                Vector2 position = player.Center + new Vector2(Main.rand.Next(-40, 40), Main.rand.Next(-40, 40));
                Dust dust = Dust.NewDustPerfect(position, DustID.Frost, Vector2.Zero);
                dust.noGravity = true;
                dust.scale = 1.4f;
            }
        }
    }
}
