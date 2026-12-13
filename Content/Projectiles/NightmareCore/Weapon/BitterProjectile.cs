using System.Collections.Generic;
using Luxcinder.Content.Buffs;
using Luxcinder.Content.Projectiles.NightmareCore.Weapon;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Projectiles.NightmareCore
{
    /// <summary>
    /// 苦恨鞭子的左键鞭击（2026-11-21）：
    /// 绘制回到原版 <see cref="Main.DrawWhip_WhipBland"/>，命中标记 EchoTag 并指定召唤物目标。
    /// 二连鞭由 <c>BitterWhipPlayer</c> 在动画中段补第二道鞭击。
    /// </summary>
    public class BitterProjectile : ModProjectile
    {
        public override string Texture => "Luxcinder/Content/Projectiles/NightmareCore/Weapon/BitterProjectile";

        public override void SetStaticDefaults()
        {
            ProjectileID.Sets.IsAWhip[Type] = true;
        }

        public override void SetDefaults()
        {
            Projectile.DefaultToWhip();

            Projectile.WhipSettings.Segments = 16; // 这是鞭子的段数
            Projectile.WhipSettings.RangeMultiplier = 1.5f;

            // 二连鞭的两道鞭是**两个独立弹幕**，各自有一份 localNPCImmunity 数组，
            // 而且原版命中时会把 npc.immune[owner] 清零，所以不需要靠"冷却"让第二道生效。
            // 反而把 localNPCHitCooldown 从原版的 -1 改成 10，会让同一道鞭贴脸时
            // （敌人一直压在鞭身上）10t 后二次结算 ⇒ 近身伤害翻倍。
            // 保持 -1：一发鞭子对同一敌人只结算一次。
            Projectile.usesLocalNPCImmunity = true;
            Projectile.localNPCHitCooldown = -1;
        }

        public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
        {
            Main.player[Projectile.owner].MinionAttackTargetNPC = target.whoAmI;

            target.AddBuff(ModContent.BuffType<EchoTag>(), 300);

            // ai[1] = 1 的鞭（右键甩出）不留刻印
            if (Projectile.ai[1] < 0.5f)
                target.GetGlobalNPC<WhipMarkGlobalNPC>().Apply();
        }

        public override bool PreDraw(ref Color lightColor)
        {
            var list = new List<Vector2>();
            Projectile.FillWhipControlPoints(Projectile, list);

            Main.DrawWhip_WhipBland(Projectile, list);
            return false;
        }
    }
}
