using Luxcinder.Functions.Features.LockedItems;
using Microsoft.Xna.Framework;
using Luxcinder.Common.Systems;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.Enums;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ObjectData;
using Luxcinder.Core;
using Luxcinder.Functions.Networking;
using Luxcinder.Content.Items.Mission;
using Luxcinder.Content.NPCs.TownNPCs.Rania;
using Luxcinder.Content.Projectiles.Mission;
using Luxcinder.Functions.Features.BuildingHints;

namespace Luxcinder.Content.Tiles.Building.AncientDeepLightPortal
{
    public class AncientDeepLightPortal : ModTile
    {
        internal const string PortalTexturePath = "Luxcinder/Content/Tiles/Building/AncientDeepLightPortal/AncientDeepLightPortal";
        internal const string LightEffectTexturePath =
            "Luxcinder/Content/Tiles/Building/AncientDeepLightPortal/AncientDeepLightPortalLightEffect";
        internal const string LightEffect2TexturePath =
            "Luxcinder/Content/Tiles/Building/AncientDeepLightPortal/AncientDeepLightPortalLightEffect2";

        #region 冉妮娅召唤调试

        private const int RaniaSummonStoneCost = 20;

        public static bool TrySummonRaniaDebugFromAnyTile(Player player, int tileX, int tileY)
        {
            if (Main.netMode == NetmodeID.MultiplayerClient || player == null || !player.active)
                return false;

            int repairedType = AncientDeepLightPortalShared.RepairedTileType;
            if (!AncientDeepLightPortalShared.TryGetTopLeft(tileX, tileY, repairedType, out Point topLeft))
                return false;

            Vector2 portalCenter = AncientDeepLightPortalShared.GetWorldCenterFromTopLeft(topLeft);
            if (Vector2.Distance(portalCenter, player.Center) > AncientDeepLightPortalShared.InteractionRangePixels)
                return false;

            int raniaType = ModContent.NPCType<Rania>();
            if (NPC.AnyNPCs(raniaType))
                return false;

            if (LuxcinderWorld.raniaSummonDebugActivated)
                return false;

            if (player.CountItem(ItemID.StoneBlock) < RaniaSummonStoneCost)
                return false;

            ConsumeItemStack(player, ItemID.StoneBlock, RaniaSummonStoneCost);

            Vector2 spawnPos = FindReasonableRaniaSpawnPos(player, portalCenter);
            int npcIndex = NPC.NewNPC(new EntitySource_TileInteraction(player, topLeft.X, topLeft.Y), (int)spawnPos.X, (int)spawnPos.Y, raniaType);
            if (npcIndex >= 0 && npcIndex < Main.maxNPCs)
            {
                Main.npc[npcIndex].netUpdate = true;
                RaniaPersistenceSystem.ExistsInWorld = true;
                RaniaPersistenceSystem.LastTileX = (int)(spawnPos.X / 16f);
                RaniaPersistenceSystem.LastTileY = (int)(spawnPos.Y / 16f);
            }

            LuxcinderWorld.raniaSummonDebugActivated = true;

            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.WorldData);

            return true;
        }

        private static Vector2 FindReasonableRaniaSpawnPos(Player player, Vector2 portalCenter)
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

            if (LuxcinderWorld.ancientDeepLightPortalActivated || LuxcinderWorld.raniaArrived)
            {
                if (PortalCollapseSystem.IsSpent)
                {
                    ShowInteractionMessage("CrystalSpent", "水晶已经碎裂，传送门沉寂了。", "The crystal has shattered. The portal is silent.");
                    return true;
                }
                ShowInteractionMessage("AlreadyActivated", "传送门已经开启，奇异石不再引起回应。", "The portal is already open; the Strange Stone no longer responds.");
                return true;
            }

            if (AncientDeepLightPortalActivationSystem.IsAnimating(topLeft) || RaniaPortalArrivalProjectile.IsActiveForPortal(topLeft))
            {
                ShowInteractionMessage("ActivationInProgress", "传送门正在开启，请等待。", "The portal is opening. Please wait.");
                return true;
            }

            if (LuxcinderWorld.IsRaniaArrivalPending)
            {
                ShowInteractionMessage("ArrivalPending", "传送门正在等待来客穿越，请等待。", "The portal is waiting for its visitor to cross. Please wait.");
                return true;
            }

            if (player.HeldItem == null || player.HeldItem.type != ModContent.ItemType<StrangeStone>() || player.HeldItem.stack <= 0)
            {
                if (LuxLockedItemPlayer.HasRelicOrInventoryItem(player, ModContent.ItemType<StrangeStone>()))
                    ShowInteractionMessage("HoldStrangeStone", "需要手持奇异石才能激活传送门。", "Hold the Strange Stone to activate the portal.");
                else if (Main.netMode == NetmodeID.MultiplayerClient)
                    LuxNet.RequestPortalSummonBoss(Mod, i, j);
                else
                    AncientDeepLightPortalAwakeningSequence.TryBegin(player, topLeft);
                return true;
            }

            if (Main.netMode == NetmodeID.MultiplayerClient)
            {
                LuxNet.RequestPortalActivate(Mod, i, j);
                return true;
            }

            if (!AncientDeepLightPortalActivationActions.TryActivate(player, topLeft))
                ShowInteractionMessage("ActivationUnavailable", "传送门暂时没有回应，请稍后再试。", "The portal is not responding. Try again shortly.");

            return true;
        }

        private static void ShowInteractionMessage(string name, string chineseFallback, string englishFallback)
        {
            string key = "Mods.Luxcinder.World.AncientDeepLightPortal." + name;
            string message = Language.GetTextValue(key);
            if (string.IsNullOrWhiteSpace(message) || string.Equals(message, key, StringComparison.Ordinal))
                message = LuxcinderLanguageSystem.CultureName.StartsWith("zh") ? chineseFallback : englishFallback;
            Main.NewText(message, Color.LightGoldenrodYellow);
        }

        public override bool PreDraw(int i, int j, SpriteBatch spriteBatch)
        {
            Tile tile = Main.tile[i, j];
            if (tile == null || !tile.HasTile)
                return false;

            if (!AncientDeepLightPortalShared.TryGetTopLeft(i, j, Type, out Point topLeft))
                return true;

            bool usePortal2 = PortalCollapseSystem.HasPower ||
                RaniaPortalArrivalProjectile.IsActiveForPortal(topLeft);

            if (!LuxcinderWorld.ancientDeepLightPortalHasTopLeft ||
                LuxcinderWorld.ancientDeepLightPortalTopLeftX != topLeft.X ||
                LuxcinderWorld.ancientDeepLightPortalTopLeftY != topLeft.Y)
            {
                LuxcinderWorld.ancientDeepLightPortalHasTopLeft = true;
                LuxcinderWorld.ancientDeepLightPortalTopLeftX = topLeft.X;
                LuxcinderWorld.ancientDeepLightPortalTopLeftY = topLeft.Y;
            }

            // An active tear must reach the compositor even while the final
            // architecture frames are still playing in front of it.
            if (usePortal2 && !AncientDeepLightPortalMaskSystem.DebugForceDisableCompositor)
            {
                if (IsActivePortalDrawAnchor(i, j, topLeft) &&
                    !AncientDeepLightPortalMaskSystem.TryDrawPortalAtTileLayer(spriteBatch, topLeft))
                    return true;
                return false;
            }

            if (AncientDeepLightPortalActivationSystem.TryGetAnimationFrame(topLeft,
                    out Texture2D animationTexture, out int frameOffsetX, out int frameOffsetY))
            {
                DrawActivationTile(
                    i,
                    j,
                    topLeft,
                    spriteBatch,
                    animationTexture,
                    frameOffsetX,
                    frameOffsetY);
                DrawActivationLightEffects(i, j, topLeft, spriteBatch);
                return false;
            }

            return true;
        }

        private static bool IsActivePortalDrawAnchor(int tileX, int tileY, Point topLeft)
        {
            int viewCenterTileX = (int)MathF.Floor(
                (Main.screenPosition.X + Main.screenWidth * 0.5f) / 16f);
            int viewCenterTileY = (int)MathF.Floor(
                (Main.screenPosition.Y + Main.screenHeight * 0.5f) / 16f);
            int anchorX = Utils.Clamp(
                viewCenterTileX,
                topLeft.X,
                topLeft.X + AncientDeepLightPortalShared.Width - 1);
            int anchorY = Utils.Clamp(
                viewCenterTileY,
                topLeft.Y,
                topLeft.Y + AncientDeepLightPortalShared.Height - 1);

            return tileX == anchorX && tileY == anchorY;
        }

        private static void DrawActivationTile(
            int tileX,
            int tileY,
            Point topLeft,
            SpriteBatch spriteBatch,
            Texture2D texture,
            int frameOffsetX,
            int frameOffsetY)
        {
            int localX = tileX - topLeft.X;
            int localY = tileY - topLeft.Y;
            Rectangle source = new(
                localX * AncientDeepLightPortalShared.FrameStep + frameOffsetX,
                localY * AncientDeepLightPortalShared.FrameStep + frameOffsetY,
                16,
                16);
            Vector2 drawOffset = Main.drawToScreen
                ? Vector2.Zero
                : new Vector2(Main.offScreenRange);
            Vector2 drawPosition = new Vector2(tileX * 16f, tileY * 16f)
                - Main.screenPosition
                + drawOffset;
            spriteBatch.Draw(texture, drawPosition, source, Lighting.GetColor(tileX, tileY));
        }

        private static void DrawActivationLightEffects(
            int tileX,
            int tileY,
            Point topLeft,
            SpriteBatch spriteBatch)
        {
            float opacity = AncientDeepLightPortalActivationSystem.GetLightEffectOpacity(topLeft);
            if (opacity <= 0.001f)
                return;

            int localX = tileX - topLeft.X;
            int localY = tileY - topLeft.Y;
            Rectangle source = new(
                localX * AncientDeepLightPortalShared.FrameStep,
                localY * AncientDeepLightPortalShared.FrameStep,
                16,
                16);
            Vector2 drawOffset = Main.drawToScreen
                ? Vector2.Zero
                : new Vector2(Main.offScreenRange);
            Vector2 drawPosition = new Vector2(tileX * 16f, tileY * 16f)
                - Main.screenPosition
                + drawOffset;
            Texture2D lightEffect = ModContent.Request<Texture2D>(LightEffectTexturePath).Value;
            Texture2D lightEffect2 = ModContent.Request<Texture2D>(LightEffect2TexturePath).Value;

            spriteBatch.Draw(lightEffect, drawPosition, source, Color.White * (opacity * 0.46f));
            spriteBatch.Draw(lightEffect2, drawPosition, source, Color.White * (opacity * 0.43f));
        }

        public override void NumDust(int i, int j, bool fail, ref int num) => num = fail ? 1 : 3;
    }
}
