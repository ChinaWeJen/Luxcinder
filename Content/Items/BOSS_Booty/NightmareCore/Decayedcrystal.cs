using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.BOSS_Booty.NightmareCore
{
    public class Decayedcrystal : ModItem //腐朽水晶
    {
        private int lifeDrainTimer = 0; // 用于控制生命值减少的计时器

        public override void SetDefaults()
        {
            Item.width = 24;
            Item.height = 24;
            Item.maxStack = 1;
            Item.value = Item.sellPrice(0, 1, 0, 0);
            Item.rare = ItemRarityID.Blue;
            Item.accessory = true;
        }

        public override void UpdateAccessory(Player player, bool hideVisual)
        {
            // 增益效果
            player.GetDamage(DamageClass.Magic) += 0.12f;
            player.GetCritChance(DamageClass.Magic) += 8;

            //计时器减少
            if (lifeDrainTimer > 0)
            {
                lifeDrainTimer--;
            }
            else
            {                
                lifeDrainTimer = 15;
            }

            // 腐化副作用
            if (player.statLife > 5)
            {
                if (lifeDrainTimer == 0) player.statLife -= 3;
                player.lifeRegenTime = 0;
            }

            // 腐化视觉效果
            if (!hideVisual)
            {
                Dust.NewDust(player.position, player.width, player.height, DustID.PurpleTorch, 0f, 0f, 150, default, 1.5f);
            }
        }
    }
}