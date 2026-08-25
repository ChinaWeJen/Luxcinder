global using System;
global using System.Collections.Generic;
global using System.Linq;
global using Microsoft.Xna.Framework;
global using Microsoft.Xna.Framework.Graphics;
global using Terraria;
global using Terraria.ID;
global using static Terraria.ModLoader.ModContent;
using Terraria.ModLoader;
using Luxcinder.Content.NPCs.TownNPCs.Siay;
using Luxcinder.Functions.Networking;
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

            if (!Main.dedServ)
            {
                try
                {
                    int siayType = ModContent.NPCType<Siay>();
                    int flipIndex = AddNPCHeadTexture(siayType, SiayAssetPaths.HeadFlip);
                    Siay.SetHeadFlipIndex(flipIndex);
                }
                catch (Exception ex)
                {
                    Logger.Error($"[SiayHead] Failed to register flip head texture: {ex.GetType().Name}: {ex.Message}");
                    Siay.SetHeadFlipIndex(-1);
                }
            }

        }

        public override void Unload()
        {
            BrightnessShader = null;
            AncientPortalShader = null;

            // 防御性释放资源：卸载阶段即使出错也不应抛出，避免 tModLoader 因卸载失败要求重启。
            try
            {
                Content.Tiles.Building.DimLightStoneTabletA.DimLightStoneTablet.UnloadRuntimeResources();
            }
            catch (Exception ex)
            {
                Logger.Error($"Error during mod unloading (runtime resources): {ex}");
            }
            finally
            {
                try
                {
                    base.Unload();
                }
                catch (Exception ex)
                {
                    Logger.Error($"Error during mod unloading (base.Unload): {ex}");
                }
            }
        }

        public override void HandlePacket(BinaryReader reader, int whoAmI)
        {
            long startPosition = reader.BaseStream.CanSeek ? reader.BaseStream.Position : -1L;
            try
            {
                LuxPacketRouter.Handle(this, reader, whoAmI);
            }
            catch (Exception ex)
            {
                long endPosition = reader.BaseStream.CanSeek ? reader.BaseStream.Position : -1L;
                long packetLength = reader.BaseStream.CanSeek ? reader.BaseStream.Length : -1L;
                Logger.Error(
                    $"[Network] Dropped malformed Luxcinder packet from peer {whoAmI} " +
                    $"(start={startPosition}, end={endPosition}, length={packetLength}). The connection remains active.",
                    ex);
            }
        }
    }
}
