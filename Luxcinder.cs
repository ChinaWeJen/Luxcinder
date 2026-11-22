global using System;
global using System.Collections.Generic;
global using System.Linq;
global using Microsoft.Xna.Framework;
global using Microsoft.Xna.Framework.Graphics;
global using Terraria;
global using Terraria.ID;
global using static Terraria.ModLoader.ModContent;
using Terraria.ModLoader;
using Luxcinder.Content.NPCs.TownNPCs.Rania;
using Luxcinder.Content.DialogueSystem.RaniaDialogue;
using Luxcinder.Functions.Networking;
using System.IO;

namespace Luxcinder
{
    // Please read https://github.com/tModLoader/tModLoader/wiki/Basic-tModLoader-Modding-Guide#mod-skeleton-contents for more information about the various files in a mod.
    public partial class Luxcinder : Mod
    {
        /// <summary>通用「检视」键（默认 Y）：mission 武器的检视动作统一挂这里；对玫瑰而言同时也是"停音乐"键。</summary>
        public static ModKeybind InspectKeybind { get; private set; }

        /// <summary>玫瑰音乐键（默认 U）：播放导入的本地音乐 / 逐首切歌。</summary>
        public static ModKeybind VowroseMusicKeybind { get; private set; }

        /// <summary>通用「套装奖励」键（默认 C）：装备套装的主动技能都挂这里。</summary>
        public static ModKeybind ArmorSetBonusKeybind { get; private set; }

        public override void Load()
        {
            // tModLoader 会按需加载资源；不要在这里堆“看似加载、实际无引用”的代码。
            InspectKeybind = KeybindLoader.RegisterKeybind(this, "Inspect", "Y");
            VowroseMusicKeybind = KeybindLoader.RegisterKeybind(this, "VowroseMusic", "U");
            ArmorSetBonusKeybind = KeybindLoader.RegisterKeybind(this, "ArmorSetBonus", "C");

            // 反编译访客彩蛋：日志留一行（对玩家无害，对拆包者友好问候）
            Common.Protection.DecompilerTaunts.GreetOnce();
            Common.Protection.DecompilerTaunts.StampWatermark();

            if (!Main.dedServ)
            {
                try
                {
                    int raniaType = ModContent.NPCType<Rania>();
                    int flipIndex = AddNPCHeadTexture(raniaType, RaniaAssetPaths.HeadFlip);
                    Rania.SetHeadFlipIndex(flipIndex);
                }
                catch (Exception ex)
                {
                    Logger.Error($"[RaniaHead] Failed to register flip head texture: {ex.GetType().Name}: {ex.Message}");
                    Rania.SetHeadFlipIndex(-1);
                }
            }

        }

        public override void Unload()
        {
            // 防御性释放资源：卸载阶段即使出错也不应抛出，避免 tModLoader 因卸载失败要求重启。
            try
            {
                InspectKeybind = null;
                VowroseMusicKeybind = null;
                ArmorSetBonusKeybind = null;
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
