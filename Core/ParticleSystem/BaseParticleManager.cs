using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Core.ParticleSystem
{
    public static class BlendStateID
    {
        public static int Alpha = 0;
        public static int NonPremult = 1;
        public static int Additive = 2;
    }

    public partial class BaseParticleManager : ModSystem
    {
        public static readonly List<BaseParticle> ActiveParticlesAlpha = [];
        public static readonly List<BaseParticle> ActiveParticlesNonPremultiplied = [];
        public static readonly List<BaseParticle> ActiveParticlesAdditive = [];
        // 先绘制先更新的粒子
        public static readonly List<BaseParticle> PriorityActiveParticlesAlpha = [];
        public static readonly List<BaseParticle> PriorityActiveParticlesNonPremultiplied = [];
        public static readonly List<BaseParticle> PriorityActiveParticlesAdditive = [];

        public int TotalDust;

        /// <summary>容量上限：超过后一次性踢掉最老的一批，避免每次 spawn 都 O(n) 搬数组。</summary>
        internal const int MaxParticlesPerList = 10000;
        internal const int TrimBatch = 512;

        /// <summary>剔除边距（像素）：屏幕外再远一点的粒子既不更新也不绘制。</summary>
        private const float CullMargin = 384f;

        /// <summary>清除世界状态时调用（例如退出世界时）。</summary>
        public override void ClearWorld()
        {
            ActiveParticlesAlpha.Clear();
            ActiveParticlesNonPremultiplied.Clear();
            ActiveParticlesAdditive.Clear();
            PriorityActiveParticlesAlpha.Clear();
            PriorityActiveParticlesNonPremultiplied.Clear();
            PriorityActiveParticlesAdditive.Clear();
        }

        // 粒子更新
        public override void PostUpdateDusts()
        {
            UpdatePriorityParticles();
            UpdateParticles();
            TotalDust = ActiveParticlesAlpha.Count + ActiveParticlesNonPremultiplied.Count + ActiveParticlesAdditive.Count
                + PriorityActiveParticlesAlpha.Count + PriorityActiveParticlesNonPremultiplied.Count + PriorityActiveParticlesAdditive.Count;
        }

        internal static void TrimIfNeeded(List<BaseParticle> particles)
        {
            if (particles.Count > MaxParticlesPerList)
                particles.RemoveRange(0, Math.Min(TrimBatch, particles.Count - MaxParticlesPerList + TrimBatch));
        }

        /// <summary>屏幕外剔除：Important 粒子永远保留。</summary>
        internal static bool IsOffscreen(BaseParticle particle)
        {
            Vector2 screen = particle.Position - Main.screenPosition;
            float margin = CullMargin + particle.Scale * 64f;
            return screen.X < -margin || screen.Y < -margin
                || screen.X > Main.screenWidth + margin || screen.Y > Main.screenHeight + margin;
        }

        private static void DrawList(List<BaseParticle> particles, BlendState blend, SamplerState sampler)
        {
            if (particles.Count == 0)
                return;

            Main.spriteBatch.Begin(SpriteSortMode.Deferred, blend, sampler, DepthStencilState.None,
                Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);
            for (int i = 0; i < particles.Count; i++)
            {
                BaseParticle particle = particles[i];
                if (!particle.Important && IsOffscreen(particle))
                    continue;

                particle.Draw(Main.spriteBatch);
            }
            Main.spriteBatch.End();
        }

        // 绘制粒子
        public static void DrawParticles(On_Main.orig_DrawDust orig, Main self)
        {
            // 调用源
            orig(self);

            DrawList(PriorityActiveParticlesAlpha, BlendState.AlphaBlend, SamplerState.PointClamp);
            DrawList(PriorityActiveParticlesAdditive, BlendState.Additive, SamplerState.PointClamp);
            DrawList(PriorityActiveParticlesNonPremultiplied, BlendState.NonPremultiplied, SamplerState.PointClamp);

            DrawList(ActiveParticlesAlpha, BlendState.AlphaBlend, SamplerState.PointClamp);
            DrawList(ActiveParticlesAdditive, BlendState.Additive, SamplerState.PointClamp);
            DrawList(ActiveParticlesNonPremultiplied, BlendState.NonPremultiplied, SamplerState.PointClamp);
        }
    }
}
