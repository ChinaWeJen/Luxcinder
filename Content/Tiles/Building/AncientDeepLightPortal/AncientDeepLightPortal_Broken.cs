using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.Enums;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ObjectData;
using Luxcinder.Functions.Net;
using Luxcinder.Core;
using Luxcinder.Content.Items.Mission;
using Luxcinder.Functions.UISystem.BuildHints;

namespace Luxcinder.Content.Tiles.Building.AncientDeepLightPortal
{
    public class AncientDeepLightPortal_Broken : ModTile
    {
        public override void SetStaticDefaults()
        {
            Main.tileFrameImportant[Type] = true;
            Main.tileNoAttach[Type] = true;
            Main.tileLavaDeath[Type] = false;
            Main.tileSolid[Type] = false;
            Main.tileSolidTop[Type] = false;
            Main.tileBlockLight[Type] = false;
            TileID.Sets.PreventsTileRemovalIfOnTopOfIt[Type] = true;
            // 注意：开启 Outlines 会让 tModLoader 在加载时强制寻找 `<贴图路径>_Highlight.png`。
            // 目前项目未提供该资源，开启会导致 MissingResourceException 进而禁用模组。
            // 如果你想要“交互高亮描边”，再补一张 `AncientDeepLightPortal_Broken_Highlight.png` 后再打开这行。
            // TileID.Sets.HasOutlines[Type] = true;

            TileObjectData.newTile.CopyFrom(TileObjectData.Style3x3);
            TileObjectData.newTile.Width = AncientDeepLightPortalShared.Width;
            TileObjectData.newTile.Height = AncientDeepLightPortalShared.Height;

            TileObjectData.newTile.CoordinateHeights = new int[AncientDeepLightPortalShared.Height];
            for (int i = 0; i < AncientDeepLightPortalShared.Height; i++)
                TileObjectData.newTile.CoordinateHeights[i] = 16;

            TileObjectData.newTile.CoordinateWidth = 16;
            TileObjectData.newTile.CoordinatePadding = 2;
            TileObjectData.newTile.Origin = new Point16(AncientDeepLightPortalShared.OriginX, AncientDeepLightPortalShared.OriginY);
            TileObjectData.newTile.AnchorBottom = new AnchorData(
                AnchorType.SolidTile | AnchorType.SolidWithTop | AnchorType.SolidSide,
                AncientDeepLightPortalShared.Width,
                0
            );

            TileObjectData.addTile(Type);
            AddMapEntry(new Color(120, 80, 150), CreateMapEntryName());
            LuxUnbreakableBuilding.Mark(this);

            // 注册“建造/修复提示 UI”（鼠标指向遗迹时显示材料需求）。
            // 这段注册是“填表”式的：
            // - IsUnlocked：解锁条件（例如持有钥匙物品/完成阶段等）
            // - Requirements：材料与数量（支持原版与 Mod 物品）
            // 修改其它建筑的提示逻辑时，优先按这个结构注册，而不是复制粘贴一整坨 PostDrawInterface。
            int keyItemType = ModContent.ItemType<StrangeStone>();
            LuxBuildHintRegistry.RegisterTile(Type, new LuxBuildHintDefinition
            {
                TryGetTopLeft = (int x, int y, out Point topLeft) => AncientDeepLightPortalShared.TryGetTopLeft(x, y, Type, out topLeft),
                WidthTiles = AncientDeepLightPortalShared.Width,
                HeightTiles = AncientDeepLightPortalShared.Height,
                InteractionRangePixels = AncientDeepLightPortalShared.InteractionRangePixels,
                IsUnlocked = player => player.HasItem(keyItemType),
                Requirements = new[]
                {
                    new LuxBuildHintRequirement(ItemID.StoneBlock, AncientDeepLightPortalShared.RequiredStone),
                    new LuxBuildHintRequirement(ItemID.Wood, AncientDeepLightPortalShared.RequiredWood),
                },
            });
        }

        public override void NumDust(int i, int j, bool fail, ref int num) => num = fail ? 1 : 3;

        public override bool RightClick(int i, int j)
        {
            Player player = Main.LocalPlayer;
            if (player == null)
                return true;
            bool isZh = Language.ActiveCulture.Name.StartsWith("zh");

            // 多格建筑交互统一基于左上角，避免点到不同 frame 导致中心点/同步范围不一致。
            if (!AncientDeepLightPortalShared.TryGetTopLeft(i, j, Type, out var ruinsTopLeft))
                return true;

            Vector2 ruinsCenter = AncientDeepLightPortalShared.GetWorldCenterFromTopLeft(ruinsTopLeft);
            if (AncientDeepLightPortalShared.DistanceToBounds(ruinsTopLeft, player.Center) > AncientDeepLightPortalShared.InteractionRangePixels)
                return true;

            // 交互顺序：
            // 1) 有 StrangeStone：走“修复”分支（材料不足时给提示）
            // 2) 没 StrangeStone：走“召唤小 Boss”分支（用于推进/调试）
            bool hasKey = player.HasItem(ModContent.ItemType<StrangeStone>());
            if (hasKey)
            {
				if (!AncientDeepLightPortalActions.HasRepairMaterials(player, out int missingStone, out int missingWood))
				{
					if (Main.netMode != NetmodeID.Server)
					{
						const string key = "Mods.Luxcinder.World.AncientDeepLightPortal.RepairMissingMaterials";
						string msg = Language.GetTextValue(key, missingStone, missingWood);
						if (string.IsNullOrWhiteSpace(msg) || string.Equals(msg, key, StringComparison.Ordinal))
							msg = isZh
								? $"修复所需材料不足：石块 {missingStone}，木材 {missingWood}"
								: $"Not enough materials to repair: Stone {missingStone}, Wood {missingWood}";
						Main.NewText(msg, Color.Orange);
					}
					return true;
				}

                if (Main.netMode == NetmodeID.MultiplayerClient)
                {
                    // 客户端只发请求，真正的修复由服务器执行（保证权威与同步）。
                    LuxNet.RequestPortalRepair(Mod, i, j);
                    return true;
                }

                if (AncientDeepLightPortalActions.TryRepairFromAnyTile(player, i, j, out var topLeft))
                {
                    SoundEngine.PlaySound(new SoundStyle("Luxcinder/Assets/Sounds/Building/WoodenStructureConstruction"), player.Center);

                    if (Main.netMode != NetmodeID.SinglePlayer)
                    {
                        NetMessage.SendTileSquare(-1, topLeft.X, topLeft.Y, AncientDeepLightPortalShared.Width, AncientDeepLightPortalShared.Height);
                        NetMessage.SendData(MessageID.WorldData);
                    }
                }

                return true;
            }

            // 没钥匙时：允许反复召唤小 Boss（避免调试卡进度）。
			if (NPC.AnyNPCs(ModContent.NPCType<Content.NPCs.Bosses.GolemScorpion.GolemScorpion>()))
			{
				if (Main.netMode != NetmodeID.Server)
				{
					const string key = "Mods.Luxcinder.World.AncientDeepLightPortal.Responding";
					string msg = Language.GetTextValue(key);
					if (string.IsNullOrWhiteSpace(msg) || string.Equals(msg, key, StringComparison.Ordinal))
						msg = isZh ? "遗迹正在回应某种存在……" : "The ruins are responding to a presence...";
					Main.NewText(msg, Color.LightGray);
				}
				return true;
			}

			if (Main.netMode != NetmodeID.Server)
			{
				const string key = "Mods.Luxcinder.World.AncientDeepLightPortal.TouchRuins";
				string msg = Language.GetTextValue(key);
				if (string.IsNullOrWhiteSpace(msg) || string.Equals(msg, key, StringComparison.Ordinal))
					msg = isZh ? "你触碰了破损的传送门遗迹，一股异样的气息开始凝聚。" : "You touch the broken portal ruins; a strange presence begins to gather.";
				Main.NewText(msg, Color.LightGray);
			}

            if (Main.netMode == NetmodeID.MultiplayerClient)
            {
                // 客户端发请求，服务器生成 NPC 并广播 SyncNPC，避免联机“各自刷各自的怪”。
                LuxNet.RequestPortalSummonBoss(Mod, i, j);
                return true;
            }

            // 在玩家周围召唤（避免直接刷在脚下造成不公平伤害）。
            AncientDeepLightPortalBossBattle.TrySummonFromBrokenPortal(player, ruinsTopLeft);

            SoundEngine.PlaySound(SoundID.Roar, player.Center);
            return true;
        }
    }
}
