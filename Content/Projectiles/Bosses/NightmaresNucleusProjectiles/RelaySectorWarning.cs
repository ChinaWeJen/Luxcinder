using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Content.Projectiles.Bosses.NightmaresNucleusProjectiles;

/// <summary>
/// 四角接力激光的**扇形紫色填充**：把虚影那两条预警线之间的 30° 整片涂出来，
/// 扫过去的部分转亮、扫完淡掉，玩家一眼能看出"哪一片会被扫到"。
/// <para>
/// 数据：ai[0] = 起始角、ai[1] = 扫过角度（度，有符号）、ai[2] = BossId+1；
/// localAI[1] = 预警 tick、localAI[2] = 正式扫射 tick（走 SendExtraAI 同步）。
/// 画在 <c>behindNPCsAndTiles</c>（和激光同层，且比光束先生成 ⇒ 垫在光束下面）。
/// </para>
/// </summary>
public sealed class RelaySectorWarning : ModProjectile
{
    /// <summary>30° 扇面切多少条软带（彼此重叠 ⇒ 看起来是连续填充）。</summary>
    private const int Slices = 26;

    /// <summary>扇面长度（世界像素），够横穿整个场地。</summary>
    private const float Radius = 2600f;

    private static readonly Color PreviewColor = new(120, 52, 205);
    private static readonly Color SweptColor = new(198, 108, 255);

    public override string Texture => "Luxcinder/Content/Projectiles/Bosses/NightmaresNucleusProjectiles/NightmareLaser1";

    public override void SetStaticDefaults()
    {
        // 扇面从角落铺到 2600px 外：只按 8×8 的投影盒裁剪会在角落出屏时整片消失
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 8000;
    }

    private float StartAngle => Projectile.ai[0];
    private float SweepRadians => MathHelper.ToRadians(Projectile.ai[1]);
    private int Timer => (int)Projectile.localAI[0];
    private int TelegraphTicks => Math.Max(1, (int)Projectile.localAI[1]);
    private int FireTicks => Math.Max(1, (int)Projectile.localAI[2]);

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
        Projectile.hide = true;
    }

    public override bool ShouldUpdatePosition() => false;

    public void Bind(float startAngle, float sweepDegrees, int telegraphTicks, int fireTicks)
    {
        Projectile.ai[0] = startAngle;
        Projectile.ai[1] = sweepDegrees;
        Projectile.localAI[1] = telegraphTicks;
        Projectile.localAI[2] = fireTicks;
        Projectile.timeLeft = telegraphTicks + fireTicks + 14;
        Projectile.netUpdate = true;
    }

    public override void SendExtraAI(BinaryWriter writer)
    {
        writer.Write(Projectile.localAI[1]);
        writer.Write(Projectile.localAI[2]);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        Projectile.localAI[1] = reader.ReadSingle();
        Projectile.localAI[2] = reader.ReadSingle();
    }

    public override void AI()
    {
        Projectile.localAI[0]++;
        if (Timer > TelegraphTicks + FireTicks + 16)
            Projectile.Kill();
    }

    public override void DrawBehind(int index, List<int> behindNPCsAndTiles, List<int> behindNPCs,
        List<int> behindProjectiles, List<int> overPlayers, List<int> overWiresUI)
    {
        behindNPCsAndTiles.Add(index);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        Texture2D strip = Assets.Register.ProceduralNoises.SoftStripPremultiplied;
        if (strip is null || strip.IsDisposed)
            return false;

        int timer = Timer;
        if (timer <= 0)
            return false;

        float heading = StartAngle;
        float sweep = SweepRadians;
        float endAngle = heading + sweep;

        // 预警期：整片逐渐显形；扫射期：已扫过部分转亮，剩余部分保持暗紫
        float telegraphT = MathHelper.Clamp(timer / (float)TelegraphTicks, 0f, 1f);
        float fireT = MathHelper.Clamp((timer - TelegraphTicks) / (float)FireTicks, 0f, 1f);
        bool firing = timer >= TelegraphTicks;

        // 扫到哪了：优先读真实光束的 rotation，读不到就用缓动近似
        float sweptEnd = heading + sweep * (1f - MathF.Pow(1f - fireT, 2.0f));
        if (firing)
        {
            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile beam = Main.projectile[i];
                if (!beam.active || beam.type != ModContent.ProjectileType<NightmareLaserBeam>())
                    continue;
                if (MathF.Abs(beam.ai[0] - heading) > 0.001f)
                    continue;
                if (Vector2.DistanceSquared(beam.Center, Projectile.Center) > 64f)
                    continue;
                sweptEnd = beam.rotation;
                break;
            }
        }
        else
        {
            sweptEnd = heading;
        }

        // 收尾淡出
        int fadeStart = TelegraphTicks + FireTicks;
        float fade = timer <= fadeStart ? 1f : MathHelper.Clamp(1f - (timer - fadeStart) / 14f, 0f, 1f);

        float previewAlpha = MathHelper.Lerp(0.12f, 0.46f, telegraphT) * fade;
        float sweptAlpha = (firing ? MathHelper.Lerp(0.62f, 0.34f, fireT) : 0f) * fade;

        Vector2 center = Projectile.Center - Main.screenPosition;
        SpriteBatch spriteBatch = Main.spriteBatch;
        Matrix view = Main.GameViewMatrix.TransformationMatrix;

        spriteBatch.End();
        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.Additive, SamplerState.LinearClamp,
            DepthStencilState.None, Main.Rasterizer, null, view);

        // 未扫到的整段（暗紫底）
        if (firing)
        {
            float remaining = endAngle - sweptEnd;
            if (MathF.Abs(remaining) > 0.002f)
                DrawFan(spriteBatch, strip, center, sweptEnd, endAngle, PreviewColor, previewAlpha);
        }
        else
        {
            DrawFan(spriteBatch, strip, center, heading, endAngle, PreviewColor, previewAlpha);
        }

        // 已扫过的那段（亮紫）
        if (sweptAlpha > 0.004f && MathF.Abs(sweptEnd - heading) > 0.002f)
            DrawFan(spriteBatch, strip, center, heading, sweptEnd, SweptColor, sweptAlpha);

        spriteBatch.End();
        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
            DepthStencilState.None, Main.Rasterizer, null, view);
        return false;
    }

    /// <summary>用软带拼出 from→to 的扇面（软带横截面自带羽化，重叠后是连续填充）。</summary>
    private static void DrawFan(SpriteBatch spriteBatch, Texture2D strip, Vector2 center,
        float fromAngle, float toAngle, Color color, float alpha)
    {
        float span = toAngle - fromAngle;
        if (alpha <= 0.004f || MathF.Abs(span) < 0.001f)
            return;

        int slices = Math.Max(2, (int)(Slices * MathF.Abs(span) / 0.5236f) + 1);
        float step = span / slices;
        float sliceWidth = MathF.Abs(step) * Radius * 1.5f;
        Vector2 origin = new(0f, strip.Height * 0.5f);
        Vector2 scale = new(Radius / strip.Width, sliceWidth / strip.Height);

        for (int i = 0; i < slices; i++)
        {
            float angle = fromAngle + step * (i + 0.5f);
            spriteBatch.Draw(strip, center, null, color * alpha, angle, origin, scale,
                SpriteEffects.None, 0f);
        }
    }
}
