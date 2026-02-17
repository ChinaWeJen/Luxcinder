global using System;
global using System.Collections.Generic;
global using System.Linq;
global using Microsoft.Xna.Framework;
global using Microsoft.Xna.Framework.Graphics;
global using Terraria;
global using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Functions.Net;
using ReLogic.Content;
using System.IO;



namespace Luxcinder
{
    // Please read https://github.com/tModLoader/tModLoader/wiki/Basic-tModLoader-Modding-Guide#mod-skeleton-contents for more information about the various files in a mod.
    public class Luxcinder : Mod
    {
        public static Effect BrightnessShader;
        public static Effect AncientPortalShader;

        public override void PostSetupContent()
        {
            if (!Main.dedServ)
            {
                BrightnessShader = Assets.Request<Effect>("Assets/Shaders/BrightnessShader", AssetRequestMode.ImmediateLoad).Value;
                AncientPortalShader = Assets.Request<Effect>("Assets/Shaders/AncientPortalShader", AssetRequestMode.ImmediateLoad).Value;
            }
        }

        public override void Load()
        {
            // tModLoader 会按需加载资源；不要在这里堆“看似加载、实际无引用”的代码。
        }

        public override void Unload()
        {
            try
            {
                // 防御性释放资源
                // tModLoader会自动处理大部分资源释放
                // 这里主要确保自定义资源的清理

                // 示例：清理静态字段或单例
                // if (MyStaticResource != null)
                // {
                //     MyStaticResource.Dispose();
                //     MyStaticResource = null;
                // }

                base.Unload();
            }
            catch (Exception ex)
            {
                Logger.Error($"Error during mod unloading: {ex}");
                throw; // 重新抛出以确保tModLoader知道卸载失败
            }
        }

        public override void HandlePacket(BinaryReader reader, int whoAmI)
        {
            LuxPacketRouter.Handle(this, reader, whoAmI);
        }
    }
}
