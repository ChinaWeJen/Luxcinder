#nullable enable
using System.Runtime.CompilerServices;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria.ModLoader;

namespace Luxcinder.Common.Graphics
{
    /// <summary>
    /// 距离场描边桥：装了 LuxSR 就用 SDF 一次画完，没装返回 false 让调用方走旧的 8 方向偏移。
    /// </summary>
    public static class SdfOutlineBridge
    {
        public static bool Available => ModLoader.HasMod("LuxSR");

        private static bool _logged;

        public static bool TryDraw(Texture2D source, Vector2 centerWorld, float rotation, float scale,
            Color outlineColor, Color fillColor, float thicknessPixels, float time)
        {
            if (!Available || source is null || source.IsDisposed)
                return false;

            return LibDraw(source, centerWorld, rotation, scale, outlineColor, fillColor, thicknessPixels, time);
        }

        [JITWhenModsEnabled("LuxSR")]
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool LibDraw(Texture2D source, Vector2 centerWorld, float rotation, float scale,
            Color outlineColor, Color fillColor, float thicknessPixels, float time)
        {
            Effect? effect = LuxSR.Common.Shaders.LuxSRShaders.SdfOutline;
            if (effect is null)
                return false;

            LuxSR.Common.Graphics.Sdf.SdfTexture? sdf =
                LuxSR.Common.Graphics.Sdf.SdfGenerator.Get(source, spread: 8f);
            if (sdf is null)
            {
                LogOnce("sdf-null");
                return false;
            }

            bool ok = LuxSR.Common.Graphics.Sdf.SdfSpriteRenderer.Draw(sdf, effect,
                centerWorld, rotation, scale, outlineColor, fillColor, thicknessPixels, time);

            LogOnce($"sdf={sdf.Width}x{sdf.Height} spread={sdf.Spread} thickness={thicknessPixels:0.00} " +
                    $"scale={scale:0.00} draw={ok}");
            return ok;
        }

        private static void LogOnce(string message)
        {
            if (_logged)
                return;

            _logged = true;
            ModLoader.GetMod("Luxcinder")?.Logger.Info($"[SdfOutline] {message}");
        }
    }
}
