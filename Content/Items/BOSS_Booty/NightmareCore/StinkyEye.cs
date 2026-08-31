using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.BOSS_Booty.NightmareCore
{
    public class StinkyEye : ModItem
    {
        public override string Texture => "Luxcinder/Content/Items/BOSS_Booty/NightmareCore/Rottencrystals";

        public override void SetDefaults()
        {
            Item.width = 24;
            Item.height = 24;
            Item.useStyle = ItemUseStyleID.Swing;
            Item.useTime = 20;
            Item.useAnimation = 20;
            Item.autoReuse = false;
            Item.consumable = true;
            Item.maxStack = 999;
            Item.noMelee = true;
            Item.noUseGraphic = true;
            Item.shoot = ModContent.ProjectileType<Projectiles.StinkyEyeProjectile>();
            Item.shootSpeed = 8f;
            Item.value = Item.sellPrice(0, 0, 20, 0);
            Item.rare = ItemRarityID.Blue;
        }

        public override bool CanUseItem(Player player)
        {
            return true;
        }

        public override bool Shoot(Player player, Terraria.DataStructures.EntitySource_ItemUse_WithAmmo source, Vector2 position, Vector2 velocity, int type, int damage, float knockback)
        {
            if (velocity == Vector2.Zero)
                velocity = new Vector2(player.direction * 4f, -3f);
            Projectile.NewProjectile(source, position, velocity, type, 0, 0f, player.whoAmI);
            return false;
        }
    }
}
