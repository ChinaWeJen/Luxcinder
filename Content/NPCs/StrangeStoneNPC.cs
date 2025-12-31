using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Content.Items.Mission;
using Luxcinder.Content.Tiles.Building;
using Terraria.GameContent;

namespace Luxcinder.Content.NPCs
{
    /// <summary>
    /// 奇怪的石头 - 传送门遗迹附近生成的小怪
    /// 条件：传送门未修复、世界上没有此NPC、玩家身上没有同名物品、玩家在传送门附近
    /// </summary>
    public class StrangeStoneNPC : ModNPC
    {
        // 传送门检测范围（像素）
        private const float PortalDetectionRange = 800f;
        // 生成检测间隔（帧）
        private const int SpawnCheckInterval = 60;

        public override string Texture => ModContent.GetModItem(ModContent.ItemType<StrangeStone>()).Texture;

        public override void SetStaticDefaults()
        {
            Main.npcFrameCount[Type] = 1;
            NPCID.Sets.DangerDetectRange[Type] = 400;
        }

        public override void SetDefaults()
        {
            NPC.width = 32;
            NPC.height = 32;
            NPC.damage = 15;
            NPC.defense = 10;
            NPC.lifeMax = 100;
            NPC.HitSound = SoundID.NPCHit1;
            NPC.DeathSound = SoundID.NPCDeath1;
            NPC.value = 0f;
            NPC.knockBackResist = 0.3f;
            NPC.aiStyle = NPCAIStyleID.Fighter; // Fighter AI
            // AIType = NPCID.Zombie;
        }

        public override void OnKill()
        {
            // 死亡时必定掉落奇怪的石头物品
            Item.NewItem(NPC.GetSource_Death(), NPC.getRect(), ModContent.ItemType<StrangeStone>());
        }

        public override float SpawnChance(NPCSpawnInfo spawnInfo)
        {
            // 不使用原版生成系统，使用自定义生成逻辑
            return 0f;
        }
    }

    /// <summary>
    /// 奇怪的石头生成系统
    /// </summary>
    public class StrangeStoneSpawnSystem : ModSystem
    {
        private int spawnTimer = 0;

        public override void PostUpdateNPCs()
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
            {
                return;
            }

            // 每 15 秒检测一次
            if (spawnTimer >= 15 * 60)
            {
                spawnTimer = 0;
            }
            spawnTimer++;

            // 只有在为 1 时检测
            if (spawnTimer > 1)
            {
                return;
            }

            // 检查是否已修复传送门
            if (LuxcinderWorld.portalRepaired)
                return;

            // 检查世界上是否已存在此NPC
            if (NPC.AnyNPCs(ModContent.NPCType<StrangeStoneNPC>()))
                return;

            // 遍历所有玩家检查条件
            foreach (Player player in Main.player)
            {
                if (!player.active || player.dead)
                    continue;

                // 检查玩家身上是否有奇怪的石头
                if (player.HasItem(ModContent.ItemType<StrangeStone>()))
                    continue;

                // 检测玩家是否在传送门遗迹附近
                if (IsPlayerNearPortalRuins(player, out Vector2 ruinsPosition))
                {
                    // 在传送门遗迹附近生成NPC
                    SpawnStrangeStone(ruinsPosition, player);
                    return;
                }
            }
        }

        /// <summary>
        /// 检测玩家是否在传送门遗迹附近
        /// </summary>
        private bool IsPlayerNearPortalRuins(Player player, out Vector2 ruinsPosition)
        {
            ruinsPosition = Vector2.Zero;
            int tileType = ModContent.TileType<AshPortalRuins>();

            // 搜索玩家周围的传送门遗迹
            int searchRadius = 50; // 搜索半径（砖块）
            int playerTileX = (int)(player.Center.X / 16);
            int playerTileY = (int)(player.Center.Y / 16);

            for (int x = playerTileX - searchRadius; x < playerTileX + searchRadius; x++)
            {
                for (int y = playerTileY - searchRadius; y < playerTileY + searchRadius; y++)
                {
                    if (x < 0 || x >= Main.maxTilesX || y < 0 || y >= Main.maxTilesY)
                        continue;

                    Tile tile = Main.tile[x, y];
                    if (tile.HasTile && tile.TileType == tileType)
                    {
                        ruinsPosition = new Vector2(x * 16, y * 16);
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>
        /// 在传送门遗迹附近生成奇怪的石头NPC
        /// </summary>
        private void SpawnStrangeStone(Vector2 ruinsPosition, Player player)
        {
            // 在遗迹附近随机位置生成
            Vector2 spawnPos = ruinsPosition + new Vector2(
                Main.rand.Next(-200, 200),
                Main.rand.Next(-100, 50)
            );

            int npcIndex = NPC.NewNPC(
                player.GetSource_FromThis(),
                (int)spawnPos.X,
                (int)spawnPos.Y,
                ModContent.NPCType<StrangeStoneNPC>()
            );

            if (Main.netMode == NetmodeID.Server && npcIndex < Main.maxNPCs)
            {
                NetMessage.SendData(MessageID.SyncNPC, -1, -1, null, npcIndex);
            }
        }
    }
}
