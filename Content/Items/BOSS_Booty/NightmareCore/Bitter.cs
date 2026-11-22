using Luxcinder.Content.Players;
using Luxcinder.Content.Projectiles;
using Luxcinder.Content.Projectiles.NightmareCore;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.BOSS_Booty.NightmareCore
{
    /// <summary>
    /// 苦恨鞭子（2026-11-21）：
    /// 左键二连鞭（第二道在动画中段补，打完 0.5 秒收势）；
    /// 右键走原版 alt-use，手臂会正常挥鞭，同时甩出血钩；钩住后再右键把目标甩到身后。
    /// </summary>
    public class Bitter : ModItem
    {
        public override void SetDefaults()
        {
            Item.DefaultToWhip(ModContent.ProjectileType<BitterProjectile>(), dmg: 24, kb: 2f, shootspeed: 4f, animationTotalTime: 30);

            Item.rare = ItemRarityID.Blue;
            Item.value = Item.sellPrice(0, 0, 50, 0);

            Item.channel = true;
        }

        public override bool AltFunctionUse(Player player) => true;

        public override bool CanUseItem(Player player)
        {
            var bp = player.GetModPlayer<BitterWhipPlayer>();

            // 右键：出钩（有钩在手/在飞/冷却中就不让起手）
            if (player.altFunctionUse == 2)
                return bp.HookReady;

            // 左键：钩住敌人期间鞭子被占住，不能鞭打；
            // 二连鞭打完的收势，0.5 秒内也不能起鞭
            return bp.ComboCooldown <= 0 && !bp.HookedOntoEnemy;
        }

        public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
            Vector2 velocity, int type, int damage, float knockback)
        {
            // 右键不生成默认鞭弹，改由 ModPlayer 一次甩出"原版鞭打 + 血钩"
            if (player.altFunctionUse == 2)
            {
                player.GetModPlayer<BitterWhipPlayer>().ThrowHook();
                return false;
            }

            return base.Shoot(player, source, position, velocity, type, damage, knockback);
        }
    }
}
