using Luxcinder.Content.Buffs;
using Luxcinder.Content.Projectiles.FleshSacrificeFang;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.BOSS_Booty.FleshSacrificeFang;

public class BloodInvokingBoneStaff : ModItem
{
    public override void SetStaticDefaults()
    {
        ItemID.Sets.GamepadWholeScreenUseRange[Type] = true;
        ItemID.Sets.LockOnIgnoresCollision[Type] = true;
        ItemID.Sets.StaffMinionSlotsRequired[Type] = 1f;
    }

    public override void SetDefaults()
    {
        Item.ResearchUnlockCount = 1;
        Item.damage = 20;
        Item.DamageType = DamageClass.Summon;
        Item.width = 40;
        Item.height = 40;
        Item.mana = 10;
        Item.useTime = 30;
        Item.useAnimation = 30;
        Item.useStyle = ItemUseStyleID.Swing;
        Item.noMelee = true;
        Item.knockBack = 2f;
        Item.value = Item.sellPrice(silver: 55);
        Item.rare = ItemRarityID.Orange;
        Item.UseSound = SoundID.Item44;
        Item.autoReuse = true;
        Item.shoot = ModContent.ProjectileType<BloodboneFang>();
        Item.buffType = ModContent.BuffType<BloodboneFangBuff>();
    }

    public override void ModifyShootStats(Player player, ref Vector2 position, ref Vector2 velocity,
        ref int type, ref int damage, ref float knockback)
    {
        position = Main.MouseWorld;
        player.LimitPointToPlayerReachableArea(ref position);
        velocity = Vector2.Zero;
    }

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        player.AddBuff(Item.buffType, 2);
        var minion = Projectile.NewProjectileDirect(source, position, velocity, type, damage, knockback, player.whoAmI);
        minion.originalDamage = Item.damage;
        return false;
    }
}
