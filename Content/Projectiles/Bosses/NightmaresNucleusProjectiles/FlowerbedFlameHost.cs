using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;
using Luxcinder.Common.Graphics.Vfx;
using Luxcinder.Content.NPCs.Bosses.NightmaresNucleus.Systems;
using ReLogic.Content;

namespace Luxcinder.Content.Projectiles.Bosses.NightmaresNucleusProjectiles;

/// <summary>
/// 花丛紫焰的"宿主弹幕"：只负责在 **弹幕 PreDraw** 这条已验证通路上画火。
/// <para>
/// 为什么不用 ModSystem.PostDrawTiles：那片场地里 PostDrawTiles + 自定义 Effect 的组合画不出来
/// （同函数里画纯 SpriteBatch 矩形却是可见的），而弹幕 PreDraw（BombardBurst / 激光）一直正常。
/// </para>
/// 由 <see cref="NightmareFlowerbedSystem"/> 保证场上恒有一只；位置固定在场地中心，不参与碰撞。
/// </summary>
public sealed class FlowerbedFlameHost : ModProjectile
{
    public override string Texture => "Luxcinder/Content/Projectiles/Bosses/NightmaresNucleusProjectiles/NightmareLaser1";

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 6000;
    }

    public override void SetDefaults()
    {
        Projectile.width = 8;
        Projectile.height = 8;
        Projectile.hostile = false;
        Projectile.friendly = false;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.penetrate = -1;
        Projectile.aiStyle = -1;
        Projectile.timeLeft = 2;
    }

    public override bool ShouldUpdatePosition() => false;

    public override void AI()
    {
        // 由系统每帧续命；本体不在 / 没有花丛时自然消失
        Projectile.timeLeft = 2;

        if (!NightmareFlowerbedSystem.HasFlowerbed())
            Projectile.Kill();
    }

    /// <summary>
    /// 挂到 overWiresUI 层：原版绘制顺序里这一层在 DrawLiquid(bg:false)（前景液体）之后
    /// （Terraria.Main.cs 73404/73408 → 73416），烟雾才会盖在水/岩浆上面；
    /// 留在默认的 DrawProjectiles 层会先画、被前景液体压住。
    /// </summary>
    public override void DrawBehind(int index, System.Collections.Generic.List<int> behindNPCsAndTiles,
        System.Collections.Generic.List<int> behindNPCs, System.Collections.Generic.List<int> behindProjectiles,
        System.Collections.Generic.List<int> overPlayers, System.Collections.Generic.List<int> overWiresUI)
    {
        overWiresUI.Add(index);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        NightmareFlowerbedSystem.DrawFlamesAt(Projectile.Center);
        return false;
    }
}
