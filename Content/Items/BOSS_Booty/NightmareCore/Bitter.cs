using System;
using Luxcinder.Content.Projectiles;
using Luxcinder.Content.Projectiles.NightmareCore;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.BOSS_Booty.NightmareCore
{
    public class Bitter : ModItem
    {
        public override void SetDefaults()
        {
            Item.DefaultToWhip(ModContent.ProjectileType<BitterProjectile>(), dmg: 24, kb: 2f, shootspeed: 4f, animationTotalTime: 30);

            Item.rare = ItemRarityID.Blue;
            Item.value = Item.sellPrice(0, 0, 50, 0);

            Item.channel = true;


        }
    }
}