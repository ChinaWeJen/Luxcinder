using System.Collections.Generic;
using Terraria.ModLoader;

namespace Luxcinder.Core.ParticleSystem
{
    public partial class BaseParticleManager : ModSystem
    {
        #region 更新主要粒子
        public static void UpdatePriorityParticles()
        {
            UpdateAlphaPriorityParticles();
            UpdateNonPremultipliedPriorityParticles();
            UpdateAdditivePriorityParticles();
        }

        public static void UpdateAlphaPriorityParticles() => UpdateList(PriorityActiveParticlesAlpha);
        public static void UpdateNonPremultipliedPriorityParticles() => UpdateList(PriorityActiveParticlesNonPremultiplied);
        public static void UpdateAdditivePriorityParticles() => UpdateList(PriorityActiveParticlesAdditive);
        #endregion

        #region 更新常规粒子
        public static void UpdateParticles()
        {
            UpdateAlphaParticles();
            UpdateNonPremultipliedParticles();
            UpdateAdditiveParticles();
        }

        public static void UpdateAlphaParticles() => UpdateList(ActiveParticlesAlpha);
        public static void UpdateNonPremultipliedParticles() => UpdateList(ActiveParticlesNonPremultiplied);
        public static void UpdateAdditiveParticles() => UpdateList(ActiveParticlesAdditive);
        #endregion

        /// <summary>
        /// 统一更新循环：
        /// 1) 屏幕外粒子只推进寿命，不跑 Update/Move（大量粒子时这是主要收益）；
        /// 2) 死亡粒子一次性 RemoveRange 清理，避免 RemoveAll 的委托与搬移开销。
        /// </summary>
        private static void UpdateList(List<BaseParticle> particles)
        {
            if (particles.Count == 0)
                return;

            int write = 0;
            for (int i = 0; i < particles.Count; i++)
            {
                BaseParticle particle = particles[i];

                if (!particle.Important && !IsOffscreen(particle))
                {
                    particle.Update();
                    particle.Move();
                }

                particle.Time++;

                if (particle.Time >= particle.Lifetime)
                {
                    particle.OnKill();
                    continue;
                }

                particles[write++] = particle;
            }

            if (write < particles.Count)
                particles.RemoveRange(write, particles.Count - write);
        }
    }
}
