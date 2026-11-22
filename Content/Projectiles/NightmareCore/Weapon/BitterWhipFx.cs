using System;
using System.Collections.Generic;
using Luxcinder.Assets.Register;
using Luxcinder.Common.Graphics.Vfx;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Content.Projectiles.NightmareCore.Weapon;

/// <summary>
/// 苦恨鞭在敌人身上留下的「刻印」（2026-11-21，DxP）：
/// 左键鞭击叠标记，右键把目标甩到墙上时伤害翻倍并消耗刻印。
/// </summary>
public sealed class WhipMarkGlobalNPC : GlobalNPC
{
    public const int Duration = 300; // 5 秒

    public override bool InstancePerEntity => true;

    public int MarkTime { get; private set; }
    public bool Marked => MarkTime > 0;

    public void Apply(int frames = Duration)
        => MarkTime = Math.Max(MarkTime, frames);

    public void Clear() => MarkTime = 0;

    public override void PostAI(NPC npc)
    {
        if (MarkTime > 0)
            MarkTime--;
    }
}

/// <summary>
/// 刻印与撞墙紫雾的绘制（2026-11-21，DxP）：
/// 刻印 = RadialPulse.fx 的紫色封印环；撞墙 = WhipSlamFog.fx 的「鞭痕撕雾」。
/// 两者都在 <see cref="PostDrawTiles"/> 里走单独一批（照项目已验证的 shader 批写法）。
/// </summary>
public sealed class BitterWhipFxSystem : ModSystem
{
    private const int BurstLife = 30;

    private sealed class Burst
    {
        public Vector2 Position;
        public Vector2 Direction;
        public int Age;
        public float Scale;
        public float Seed;
    }

    private static readonly List<Burst> Bursts = new();
    private static Texture2D _pixel;

    /// <summary>
    /// 撞墙爆发：鞭痕状紫色撕雾（可由 BitterHook 调用）。
    /// impactDirection = 这一下抽击的走向，决定鞭痕朝哪撕；不给就随机一个方向。
    /// </summary>
    public static void SpawnSlamBurst(Vector2 position, float scale, Vector2 impactDirection = default)
    {
        Vector2 dir = impactDirection.LengthSquared() > 0.0001f
            ? impactDirection.SafeNormalize(Vector2.UnitX)
            : Main.rand.NextVector2CircularEdge(1f, 1f);

        Bursts.Add(new Burst
        {
            Position = position,
            Direction = dir,
            Scale = Math.Max(0.4f, scale),
            Seed = Main.rand.NextFloat()
        });
    }

    public override void PostUpdateEverything()
    {
        for (int i = Bursts.Count - 1; i >= 0; i--)
        {
            if (++Bursts[i].Age >= BurstLife)
                Bursts.RemoveAt(i);
        }
    }

    public override void Unload()
    {
        Bursts.Clear();
        _pixel = null;
    }

    public override void PostDrawTiles()
    {
        if (Main.dedServ || Main.gameMenu)
            return;

        Effect pulse = LuxShader.RadialPulse;
        Effect fog = LuxShader.WhipSlamFog;
        Texture2D noise = LuxNoiseTextures.Soft;

        bool hasMarks = pulse is not null && !pulse.IsDisposed && AnyMarkedNpc();
        bool hasBursts = fog is not null && !fog.IsDisposed && Bursts.Count > 0;
        if ((!hasMarks && !hasBursts) || noise is null || noise.IsDisposed)
            return;

        EnsurePixel();

        Matrix view = Main.GameViewMatrix.TransformationMatrix;
        Matrix projection = Matrix.CreateOrthographicOffCenter(
            0f, Main.instance.GraphicsDevice.Viewport.Width,
            Main.instance.GraphicsDevice.Viewport.Height, 0f, 0f, 1f);
        Vector2 zoom = Main.GameViewMatrix.Zoom;
        float time = Main.GlobalTimeWrappedHourly;

        Main.spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.Additive, SamplerState.LinearWrap,
            DepthStencilState.None, RasterizerState.CullNone, null, view);

        try
        {
            if (hasMarks)
                DrawMarks(pulse, noise, view * projection, zoom, time);

            if (hasBursts)
                DrawBursts(fog, noise, view * projection, zoom, time);
        }
        finally
        {
            Main.spriteBatch.End();
        }
    }

    private static bool AnyMarkedNpc()
    {
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (npc.active && npc.GetGlobalNPC<WhipMarkGlobalNPC>().Marked)
                return true;
        }

        return false;
    }

    private static void EnsurePixel()
    {
        if (_pixel is not null && !_pixel.IsDisposed)
            return;

        _pixel = new Texture2D(Main.instance.GraphicsDevice, 1, 1);
        _pixel.SetData(new[] { Color.White });
    }

    /// <summary>刻印：贴在被标记者身上的紫色封印环，随时间呼吸。</summary>
    private static void DrawMarks(Effect effect, Texture2D noise, Matrix projection, Vector2 zoom, float time)
    {
        Vector3 main = new Color(58, 14, 96).ToVector3();
        Vector3 secondary = new Color(206, 132, 255).ToVector3();

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active)
                continue;

            WhipMarkGlobalNPC mark = npc.GetGlobalNPC<WhipMarkGlobalNPC>();
            if (!mark.Marked)
                continue;

            float remain = mark.MarkTime / (float)WhipMarkGlobalNPC.Duration;
            float sizePx = MathHelper.Clamp(Math.Max(npc.width, npc.height) * 2.1f + 44f, 60f, 240f);
            Vector2 worldSize = new Vector2(sizePx) * zoom;
            float progress = 0.42f + 0.16f * MathF.Sin(time * 4.4f + npc.whoAmI);

            if (!VfxMaterials.TryConfigureSpriteField(effect,
                    new SpriteFieldMaterial(progress, worldSize, main, secondary), projection, time))
                return;

            effect.CurrentTechnique.Passes[0].Apply();
            Main.instance.GraphicsDevice.Textures[1] = noise;
            Main.instance.GraphicsDevice.SamplerStates[1] = SamplerState.LinearWrap;

            Main.spriteBatch.Draw(_pixel, npc.Center - Main.screenPosition, null,
                Color.White * MathHelper.Clamp(remain * 1.8f, 0f, 1f), 0f, new Vector2(0.5f),
                new Vector2(sizePx), SpriteEffects.None, 0f);
        }
    }

    /// <summary>撞墙爆发：WhipSlamFog 的鞭痕撕雾（横向裂口 + 烟团 + 飞溅，不是圆球形雾团）。</summary>
    private static void DrawBursts(Effect effect, Texture2D noise, Matrix projection, Vector2 zoom, float time)
    {
        Vector3 main = new Color(80, 26, 128).ToVector3();
        Vector3 secondary = new Color(200, 144, 255).ToVector3();

        foreach (Burst burst in Bursts)
        {
            float t = burst.Age / (float)BurstLife;
            float sizePx = 236f * burst.Scale * (0.72f + 0.60f * t);
            Vector2 worldSize = new Vector2(sizePx) * zoom;
            float opacity = (1f - t) * (1f - t) * (1f - 0.3f * t);

            if (!VfxMaterials.TryConfigureWhipSlamFog(effect,
                    new WhipSlamFogMaterial(t, opacity, burst.Seed, worldSize, burst.Direction,
                        main, secondary), projection, time))
                return;

            effect.CurrentTechnique.Passes[0].Apply();
            Main.instance.GraphicsDevice.Textures[1] = noise;
            Main.instance.GraphicsDevice.SamplerStates[1] = SamplerState.LinearWrap;

            Main.spriteBatch.Draw(_pixel, burst.Position - Main.screenPosition, null, Color.White,
                0f, new Vector2(0.5f), new Vector2(sizePx), SpriteEffects.None, 0f);
        }
    }
}
