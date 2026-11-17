using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.Mission.One
{
    public class StrandedLogbook : ModItem
    {
        public override bool OnPickup(Player player)
        {
            global::Luxcinder.Content.Tiles.Building.StoryRuins.RuinsRestorationWorldSystem.MarkRewardClaimed(Type);
            return true;
        }

        public override void SetDefaults()
        {
            Item.width = 24;
            Item.height = 24;
            Item.maxStack = 1;
            Item.rare = ItemRarityID.Green; // 青色稀有度
            Item.value = Item.buyPrice(0, 10, 0, 0);
        }

        public override void UpdateInventory(Player player)
        {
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
