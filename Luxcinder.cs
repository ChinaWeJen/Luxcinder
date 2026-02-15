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
using Luxcinder.Functions.MissionSystem;
using Luxcinder.Functions.MissionSystem.Core;
using Luxcinder.Functions.Net;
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

                case LuxPacketId.Portal_TryRepair:
                    if (Main.netMode != NetmodeID.Server)
                        return;

                    short tileX = reader.ReadInt16();
                    short tileY = reader.ReadInt16();
                    var player = Main.player[whoAmI];

                    if (player != null && player.active)
                    {
                        if (Content.Tiles.Building.AncientDeepLightPortal.AncientDeepLightPortalActions.TryRepairFromAnyTile(
                                player, tileX, tileY, out var topLeft))
                        {
                            NetMessage.SendTileSquare(-1, topLeft.X, topLeft.Y,
                                Content.Tiles.Building.AncientDeepLightPortal.AncientDeepLightPortalShared.Width,
                                Content.Tiles.Building.AncientDeepLightPortal.AncientDeepLightPortalShared.Height);
                            NetMessage.SendData(MessageID.WorldData);
                        }
                    }
                    return;

                case LuxPacketId.Portal_SummonBoss:
                    if (Main.netMode != NetmodeID.Server)
                        return;

                    short summonTileX = reader.ReadInt16();
                    short summonTileY = reader.ReadInt16();
                    var summonPlayer = Main.player[whoAmI];

                    if (summonPlayer == null || !summonPlayer.active)
                        return;

                    int brokenType = Content.Tiles.Building.AncientDeepLightPortal.AncientDeepLightPortalShared.BrokenTileType;
                    if (!Content.Tiles.Building.AncientDeepLightPortal.AncientDeepLightPortalShared.TryGetTopLeft(
                            summonTileX, summonTileY, brokenType, out var summonTopLeft))
                    {
                        return;
                    }

                    if (NPC.AnyNPCs(ModContent.NPCType<Content.NPCs.Bosses.GolemScorpion.GolemScorpion>()))
                        return;

                    Vector2 ruinsCenter = Content.Tiles.Building.AncientDeepLightPortal.AncientDeepLightPortalShared.GetWorldCenterFromTopLeft(summonTopLeft);
                    if (Vector2.Distance(ruinsCenter, summonPlayer.Center) > Content.Tiles.Building.AncientDeepLightPortal.AncientDeepLightPortalShared.InteractionRangePixels)
                        return;
                    Vector2 spawnPos = ruinsCenter + new Vector2(Main.rand.Next(-200, 200), Main.rand.Next(-100, 50));

                    int npcIndex = NPC.NewNPC(
                        summonPlayer.GetSource_FromThis(),
                        (int)spawnPos.X,
                        (int)spawnPos.Y,
                        ModContent.NPCType<Content.NPCs.Bosses.GolemScorpion.GolemScorpion>()
                    );
                    if (npcIndex >= 0 && npcIndex < Main.maxNPCs)
                        NetMessage.SendData(MessageID.SyncNPC, -1, -1, null, npcIndex);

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
