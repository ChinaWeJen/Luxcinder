#nullable enable
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Common.Graphics
{
    /// <summary>
    /// GPU 粒子爆发管理器：统一持有活跃爆发，在 OnPostDraw 里用裸设备一次性画完。
    /// 不碰 SpriteBatch 的 Begin/End（和 ScreenShatter 一样），避免把批次留在打开状态。
    /// </summary>
    internal sealed class GpuBurstSystem : ModSystem
    {
        private static readonly List<GpuBurstHandle> Active = new();

        public static bool Available => GpuBurstBridge.Available;

        public static void Spawn(GpuBurstHandle? handle)
        {
            if (handle is not null)
                Active.Add(handle);
        }

        public override void Load()
        {
            if (!Main.dedServ)
                Main.OnPostDraw += DrawAll;
        }

        public override void Unload()
        {
            Main.OnPostDraw -= DrawAll;
            Active.Clear();
        }

        public override void OnWorldUnload() => Active.Clear();

        public override void PostUpdateEverything()
        {
            if (Active.Count == 0)
                return;

            float time = Main.GlobalTimeWrappedHourly;
            for (int i = Active.Count - 1; i >= 0; i--)
            {
                if (GpuBurstBridge.IsExpired(Active[i], time))
                    Active.RemoveAt(i);
            }
        }

        private static void DrawAll(GameTime gameTime)
        {
            if (Active.Count == 0 || Main.dedServ || Main.gameMenu)
                return;

            float time = Main.GlobalTimeWrappedHourly;
            for (int i = 0; i < Active.Count; i++)
                GpuBurstBridge.Draw(Active[i], time);
        }
    }
}
