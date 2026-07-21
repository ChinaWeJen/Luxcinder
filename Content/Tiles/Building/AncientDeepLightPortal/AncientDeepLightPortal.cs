using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.Enums;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ObjectData;
using Luxcinder.Core;
using Luxcinder.Functions.Net;
using Luxcinder.Content.NPCs.Siay;
using Luxcinder.Content.Items.Mission;
using Luxcinder.Functions.UISystem.BuildHints;

namespace Luxcinder.Content.Tiles.Building.AncientDeepLightPortal
{
    public class AncientDeepLightPortal : ModTile
    {
        internal const string PortalTexturePath = "Luxcinder/Content/Tiles/Building/AncientDeepLightPortal/AncientDeepLightPortal";
        internal const string Portal2TexturePath = "Luxcinder/Content/Tiles/Building/AncientDeepLightPortal/AncientDeepLightPortal2";

        #region 希娅召唤调试

        private const int SiaySummonStoneCost = 20;

        public static bool TrySummonSiayDebugFromAnyTile(Player player, int tileX, int tileY)
        {
            if (Main.netMode == NetmodeID.MultiplayerClient || player == null || !player.active)
                return false;

            int repairedType = AncientDeepLightPortalShared.RepairedTileType;
            if (!AncientDeepLightPortalShared.TryGetTopLeft(tileX, tileY, repairedType, out Point topLeft))
                return false;

            Vector2 portalCenter = AncientDeepLightPortalShared.GetWorldCenterFromTopLeft(topLeft);
            if (Vector2.Distance(portalCenter, player.Center) > AncientDeepLightPortalShared.InteractionRangePixels)
                return false;

            int siayType = ModContent.NPCType<Siay>();
            if (NPC.AnyNPCs(siayType))
                return false;

            if (LuxcinderWorld.siaySummonDebugActivated)
                return false;

            if (player.CountItem(ItemID.StoneBlock) < SiaySummonStoneCost)
                return false;

            ConsumeItemStack(player, ItemID.StoneBlock, SiaySummonStoneCost);

            Vector2 spawnPos = FindReasonableSiaySpawnPos(player, portalCenter);
            int npcIndex = NPC.NewNPC(new EntitySource_TileInteraction(player, topLeft.X, topLeft.Y), (int)spawnPos.X, (int)spawnPos.Y, siayType);
            if (npcIndex >= 0 && npcIndex < Main.maxNPCs)
            {
                Main.npc[npcIndex].netUpdate = true;
                SiayPersistenceSystem.ExistsInWorld = true;
                SiayPersistenceSystem.LastTileX = (int)(spawnPos.X / 16f);
                SiayPersistenceSystem.LastTileY = (int)(spawnPos.Y / 16f);
            }

            LuxcinderWorld.siaySummonDebugActivated = true;

            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.WorldData);

            return true;
        }

        private static Vector2 FindReasonableSiaySpawnPos(Player player, Vector2 portalCenter)
        {
            Vector2 fallback = player.Center + new Vector2(player.direction * 64f, -16f);
            int attempts = 80;

            for (int attempt = 0; attempt < attempts; attempt++)
            {
                float offX = Main.rand.NextFloat(-10f, 10f) * 16f;
                float startY = portalCenter.Y - Main.rand.NextFloat(6f, 14f) * 16f;
                float x = portalCenter.X + offX;

                int tileX = Utils.Clamp((int)(x / 16f), 10, Main.maxTilesX - 11);
                int tileY = Utils.Clamp((int)(startY / 16f), 10, Main.maxTilesY - 11);

                int foundSolidY = -1;
                int scanEnd = System.Math.Min(tileY + 120, Main.maxTilesY - 11);
                for (int yy = tileY; yy <= scanEnd; yy++)
                {
                    if (!WorldGen.SolidOrSlopedTile(tileX, yy))
                        continue;
                    foundSolidY = yy;
                    break;
                }

                if (foundSolidY == -1)
                    continue;

                Vector2 pos = new Vector2(tileX * 16f + 8f, foundSolidY * 16f - 16f);
                if (Collision.SolidCollision(pos - new Vector2(10f, 32f), 20, 48))
                    continue;

                return pos;
            }

            return fallback;
        }

        private static void ConsumeItemStack(Player player, int itemType, int amount)
        {
            int remaining = amount;
            for (int i = 0; i < player.inventory.Length && remaining > 0; i++)
            {
                Item item = player.inventory[i];
                if (item == null || item.type != itemType || item.stack <= 0)
                    continue;

                int take = remaining < item.stack ? remaining : item.stack;
                item.stack -= take;
                remaining -= take;

                if (item.stack <= 0)
                    item.TurnToAir();
            }
        }

        #endregion

        public override void SetStaticDefaults()
        {
            Main.tileFrameImportant[Type] = true;
            Main.tileNoAttach[Type] = true;
            Main.tileLavaDeath[Type] = false;
            Main.tileSolid[Type] = false;
            Main.tileSolidTop[Type] = false;
            Main.tileBlockLight[Type] = false;
            TileID.Sets.PreventsTileRemovalIfOnTopOfIt[Type] = true;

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
            AddMapEntry(new Color(150, 150, 150), CreateMapEntryName());
            LuxUnbreakableBuilding.Mark(this);

            LuxBuildHintRegistry.RegisterTile(Type, new LuxBuildHintDefinition
            {
                TryGetTopLeft = (int x, int y, out Point topLeft) =>
                    AncientDeepLightPortalShared.TryGetTopLeft(x, y, Type, out topLeft),
                WidthTiles = AncientDeepLightPortalShared.Width,
                HeightTiles = AncientDeepLightPortalShared.Height,
                InteractionRangePixels = AncientDeepLightPortalShared.InteractionRangePixels,
                IsUnlocked = _ => false,
                Requirements = System.Array.Empty<LuxBuildHintRequirement>(),
            });
        }

        public override bool RightClick(int i, int j)
        {
            Player player = Main.LocalPlayer;
            if (player == null || !player.active)
                return false;

            if (!AncientDeepLightPortalShared.TryGetTopLeft(i, j, Type, out var topLeft))
                return true;

            if (AncientDeepLightPortalShared.DistanceToBounds(topLeft, player.Center) > AncientDeepLightPortalShared.InteractionRangePixels)
                return true;

            if (!AncientDeepLightPortalBossBattle.CanStart())
                return true;

            if (Main.netMode == NetmodeID.MultiplayerClient)
            {
                LuxNet.RequestPortalSummonBoss(Mod, i, j);
                return true;
            }

            return AncientDeepLightPortalBossBattle.TrySummonFromPortal(player, topLeft);
        }

        public override bool PreDraw(int i, int j, SpriteBatch spriteBatch)
        {
            Tile tile = Main.tile[i, j];
            if (tile == null || !tile.HasTile)
                return false;

            if (!AncientDeepLightPortalShared.TryGetTopLeft(i, j, Type, out Point topLeft))
                return true;

            bool isAnimating = AncientDeepLightPortalActivationSystem.IsAnimating(topLeft);
            bool usePortal2 = LuxcinderWorld.ancientDeepLightPortalActivated;

            if (!LuxcinderWorld.ancientDeepLightPortalHasTopLeft ||
                LuxcinderWorld.ancientDeepLightPortalTopLeftX != topLeft.X ||
                LuxcinderWorld.ancientDeepLightPortalTopLeftY != topLeft.Y)
            {
                LuxcinderWorld.ancientDeepLightPortalHasTopLeft = true;
                LuxcinderWorld.ancientDeepLightPortalTopLeftX = topLeft.X;
                LuxcinderWorld.ancientDeepLightPortalTopLeftY = topLeft.Y;
            }

            if (!usePortal2 && !isAnimating)
                return true;

            return false;
        }

        public override void NumDust(int i, int j, bool fail, ref int num) => num = fail ? 1 : 3;
    }
}
