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

            // 二连鞭：两道鞭之间要能各自结算，别被同一次无敌帧吃掉
            Projectile.usesLocalNPCImmunity = true;
            Projectile.localNPCHitCooldown = 10;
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
            List<Vector2> list = new List<Vector2>();
            Projectile.FillWhipControlPoints(Projectile, list);

            Main.DrawWhip_WhipBland(Projectile, list);
            return false;
        }
    }
}
