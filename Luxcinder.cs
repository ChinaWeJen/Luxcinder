global using System;
global using System.Collections.Generic;
global using System.Linq;
global using Microsoft.Xna.Framework;
global using Microsoft.Xna.Framework.Graphics;
global using Terraria;
global using Terraria.ID;
using Terraria.Audio;
using Terraria.ModLoader;
using Luxcinder.Content.Menu;
using Luxcinder.Functions.Flow.NpcTalk;
using Luxcinder.Functions.MissionSystem;
using Luxcinder.Functions.MissionSystem.Core;
using Luxcinder.Functions.Net;
using Luxcinder.Functions.NPCChat.Scripting;
using Luxcinder.Functions.UISystem;
using Luxcinder.Functions.MissionSystem.UI;
using ReLogic.Content;
using System.IO;



namespace Luxcinder
{
    // Please read https://github.com/tModLoader/tModLoader/wiki/Basic-tModLoader-Modding-Guide#mod-skeleton-contents for more information about the various files in a mod.
    public class Luxcinder : Mod
    {
        public static int m54Music;
        public static int beachMusic;

        public static Effect BrightnessShader;

        public override void PostSetupContent()
        {
            if (!Main.dedServ)
            {
                BrightnessShader = Assets.Request<Effect>("Assets/Shaders/BrightnessShader", AssetRequestMode.ImmediateLoad).Value;
            }
        }

        public override void Load()
        {
            // 注册Golden Guards死亡碎块Gore

            // 安全加载音乐资源
            MusicLoader.GetMusicSlot("Luxcinder/Assets/MenuSounds/MenuMusic/TheDeepSea");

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
            LuxPacketId id = (LuxPacketId)reader.ReadByte();
            switch (id)
            {
                case LuxPacketId.NpcTalk_RequestStart:
                case LuxPacketId.NpcTalk_Advance:
                case LuxPacketId.NpcTalk_Select:
                case LuxPacketId.NpcTalk_Cancel:
                case LuxPacketId.NpcTalk_Yield:
                case LuxPacketId.NpcTalk_End:
                    NpcTalkNet.HandlePacket(this, reader, whoAmI, id);
                    return;

                case LuxPacketId.Ui_OpenMissionAcceptance:
                    if (Main.netMode != NetmodeID.Server)
                        LuxUISystem.SetActive<MissionAcceptanceLayer>(true);
                    return;

                case LuxPacketId.Mission_SyncStatus:
                    if (Main.netMode == NetmodeID.Server)
                        return;
                    string missionId = reader.ReadString();
                    var status = (MissionStatus)reader.ReadByte();
                    Main.LocalPlayer.GetModPlayer<MissionPlayer>().ApplyNetStatus(missionId, status);
                    return;

                case LuxPacketId.Dialogue_StateDelta:
                case LuxPacketId.Dialogue_PlayerStateFull:
                    DialogueStateNet.HandlePacket(this, reader, whoAmI, id);
                    return;

                default:
                    Logger.Warn($"Unknown packet id: {(byte)id}");
                    return;
            }
        }

        // 自定义Gore类
        public class GoldenGuardGore : ModGore
        {
            private readonly string _texturePath;
            private readonly int _index;

            public GoldenGuardGore(string texturePath, int index)
            {
                _texturePath = texturePath;
                _index = index;
            }

            public override void SetStaticDefaults()
            {
                Terraria.ID.GoreID.Sets.SpecialAI[Type] = 0;
            }

            public override string Texture => _texturePath;

            public override string Name => $"GoldenGuardGore_{_index}";
        }
    }
}
