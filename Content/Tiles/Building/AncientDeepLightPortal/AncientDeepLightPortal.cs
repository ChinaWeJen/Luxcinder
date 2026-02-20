using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.Enums;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ObjectData;
using Luxcinder.Core;
using Luxcinder.Functions.Net;
using Luxcinder.Content.NPCs.Siay;

namespace Luxcinder.Content.Tiles.Building.AncientDeepLightPortal
{
    public class AncientDeepLightPortal : ModTile
    {
        private const string Portal2TexturePath = "Luxcinder/Content/Tiles/Building/AncientDeepLightPortal/AncientDeepLightPortal2";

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

                // 希娅一旦被召唤/出现过，就应当持久存在（退出重进也会恢复）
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
            // “先这样”：先保证大概率不刷进方块里，优先刷在传送门附近的地表上方。
            // 失败则回退到玩家附近，避免阻塞流程。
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
        }

        public override bool RightClick(int i, int j)
        {
            Player player = Main.LocalPlayer;
            if (player == null || !player.active)
                return false;

            if (Main.netMode == NetmodeID.MultiplayerClient)
            {
                LuxNet.RequestPortalSummonSiayDebug(Mod, i, j);
                return true;
            }

            return TrySummonSiayDebugFromAnyTile(player, i, j);
        }

        public override bool PreDraw(int i, int j, SpriteBatch spriteBatch)
        {
            Tile tile = Main.tile[i, j];
            if (tile == null || !tile.HasTile)
                return false;

            // 这是一栋超大多格 Tile：禁止每一格都绘制/切 SpriteBatch，否则玩家在建筑附近会爆卡。
            // 只允许左上角绘制整栋结构一次；若无法解析左上角则回退到原版逐格绘制（避免“有碰撞但看不见”）。
            if (!AncientDeepLightPortalShared.TryGetTopLeft(i, j, Type, out Point topLeft))
                return true;
            if (topLeft.X != i || topLeft.Y != j)
                return false;

            bool usePortal2 = LuxcinderWorld.siaySummonDebugActivated;
            string texPath = usePortal2 ? Portal2TexturePath : Texture;

            Texture2D tileTexture = ModContent.Request<Texture2D>(texPath).Value;

            bool useShader = usePortal2 && Luxcinder.AncientPortalShader != null && !Main.dedServ;
            if (useShader)
            {
                spriteBatch.End();
                spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, Main.DefaultSamplerState, DepthStencilState.None, RasterizerState.CullNone, Luxcinder.AncientPortalShader, Main.GameViewMatrix.TransformationMatrix);

                Texture2D portalTexture = ModContent.Request<Texture2D>("Luxcinder/Assets/Textures/Tiles/AncientPortalWorld").Value;
                Main.graphics.GraphicsDevice.Textures[1] = portalTexture;
            }

            DrawFullStructure(i, j, tileTexture, spriteBatch, worldSpace: useShader);

            if (useShader)
            {
                spriteBatch.End();
                spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState, DepthStencilState.None, RasterizerState.CullNone, null, Main.GameViewMatrix.TransformationMatrix);
            }
            return false;
        }

        private void DrawFullStructure(int topLeftI, int topLeftJ, Texture2D tileTexture, SpriteBatch spriteBatch, bool worldSpace)
        {
            int w = AncientDeepLightPortalShared.Width;
            int h = AncientDeepLightPortalShared.Height;
            int type = Type;
            Vector2 zero = Main.drawToScreen ? Vector2.Zero : new Vector2(Main.offScreenRange);

            for (int dx = 0; dx < w; dx++)
            {
                int x = topLeftI + dx;
                if (x < 0 || x >= Main.maxTilesX)
                    continue;

                for (int dy = 0; dy < h; dy++)
                {
                    int y = topLeftJ + dy;
                    if (y < 0 || y >= Main.maxTilesY)
                        continue;

                    Tile t = Main.tile[x, y];
                    if (t == null || !t.HasTile || t.TileType != type)
                        continue;

                    Vector2 drawPos = worldSpace
                        ? new Vector2(x * 16f, y * 16f)
                        : new Vector2(x * 16f - Main.screenPosition.X, y * 16f - Main.screenPosition.Y) + zero;
                    Rectangle sourceRect = new Rectangle(t.TileFrameX, t.TileFrameY, 16, 16);
                    Color lightColor = Lighting.GetColor(x, y);
                    spriteBatch.Draw(tileTexture, drawPos, sourceRect, lightColor);
                }
            }
        }
        public override void NumDust(int i, int j, bool fail, ref int num) => num = fail ? 1 : 3;

    }
}
