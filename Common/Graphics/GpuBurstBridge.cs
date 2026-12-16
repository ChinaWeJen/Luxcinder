#nullable enable
using System.Runtime.CompilerServices;
using Microsoft.Xna.Framework;
using Terraria.ModLoader;

namespace Luxcinder.Common.Graphics
{
    /// <summary>GPU 粒子爆发句柄（内部持有 LuxSR 类型，只在桥内强转）。</summary>
    public sealed class GpuBurstHandle
    {
        internal object Burst { get; }

        internal GpuBurstHandle(object burst) => Burst = burst;
    }

    /// <summary>
    /// 无状态 GPU 粒子桥：装了 LuxSR 用顶点着色器算轨迹，没装返回 null（调用方什么也不做）。
    /// </summary>
    public static class GpuBurstBridge
    {
        public static bool Available => ModLoader.HasMod("LuxSR");

        private static bool _logged;

        public static GpuBurstHandle? Spawn(int count, Vector2 origin, Vector2 direction, float spreadRadians,
            float speedMin, float speedMax, float life, float size, Color color)
        {
            if (!Available)
                return null;

            object? burst = LibSpawn(count, origin, direction, spreadRadians, speedMin, speedMax, life, size, color);
            if (!_logged)
            {
                _logged = true;
                ModLoader.GetMod("Luxcinder")?.Logger.Info($"[GpuBurst] spawn ok={burst is not null}");
            }

            return burst is null ? null : new GpuBurstHandle(burst);
        }

        public static bool Draw(GpuBurstHandle? handle, float time)
        {
            if (handle is null)
                return false;

            bool ok = LibDraw(handle.Burst, time);
            if (!_drawLogged)
            {
                _drawLogged = true;
                ModLoader.GetMod("Luxcinder")?.Logger.Info($"[GpuBurst] draw={ok}");
            }

            return ok;
        }

        private static bool _drawLogged;

        public static bool IsExpired(GpuBurstHandle? handle, float time)
            => handle is not null && LibIsExpired(handle.Burst, time);

        [JITWhenModsEnabled("LuxSR")]
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool LibIsExpired(object burst, float time)
            => burst is LuxSR.Common.Graphics.Gpu.GpuParticleBurst particles && particles.IsExpired(time);

        [JITWhenModsEnabled("LuxSR")]
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static object? LibSpawn(int count, Vector2 origin, Vector2 direction, float spreadRadians,
            float speedMin, float speedMax, float life, float size, Color color)
        {
            if (LuxSR.Common.Shaders.LuxSRShaders.GpuBurst is null)
                return null;

            return new LuxSR.Common.Graphics.Gpu.GpuParticleBurst(count, origin, direction, spreadRadians,
                speedMin, speedMax, life, size, color);
        }

        [JITWhenModsEnabled("LuxSR")]
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool LibDraw(object burst, float time)
        {
            var effect = LuxSR.Common.Shaders.LuxSRShaders.GpuBurst;
            if (effect is null || burst is not LuxSR.Common.Graphics.Gpu.GpuParticleBurst particles)
                return false;

            return particles.Draw(effect, time);
        }
    }
}
