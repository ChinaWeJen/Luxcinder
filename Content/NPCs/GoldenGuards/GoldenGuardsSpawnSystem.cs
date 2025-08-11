using System;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Content.NPCs.GoldenGuards;
using Luxcinder.Content.NPCs.GoldenGuards.GuardFolder;
using Luxcinder.Content.NPCs.GoldenGuards.MechanicalFlyFolder;
using Luxcinder.Content.NPCs.GoldenGuards.HolyRelicDomeFolder;

namespace Luxcinder.Content.NPCs.GoldenGuards
{
    public class GoldenGuardsSpawnSystem : ModSystem
    {
        private const int SpawnInterval = 25*60; // 生成间隔（帧，25秒）
        private int spawnTimer;

        public override void PostUpdateWorld()
        {
            // 只在服务器端处理生成逻辑
            if (Main.netMode == NetmodeID.MultiplayerClient)
                return;

            // 更新计时器
            spawnTimer++;
            if (spawnTimer < SpawnInterval)
                return;

            spawnTimer = 0;

            // 检查生成条件
            if (!CanSpawnGoldenGuards())
                return;

            // 生成2-3只怪物
            int spawnCount = Main.rand.Next(2, 4);
            for (int i = 0; i < spawnCount; i++)
            {
                SpawnGoldenGuard();
            }
        }

        private bool CanSpawnGoldenGuards()
        {
            // 检查玩家是否活跃
            if (!Main.LocalPlayer.active || Main.LocalPlayer.dead)
                return false;

            // 检查生态（森林）
            if (!Main.LocalPlayer.ZoneForest)
                return false;

            // 检查时间（白天）
            if (!Main.dayTime)
                return false;

            return true;
        }

        private void SpawnGoldenGuard()
        {
            // 随机选择怪物类型（权重分配）
            int npcType;
            int randomValue = Main.rand.Next(10);

            switch (randomValue)
            {
                case 0:
                case 1:
                case 2:
                case 3:
                    npcType = ModContent.NPCType<Guard>(); // 40%概率
                    break;
                case 4:
                case 5:
                case 6:
                case 7:
                    npcType = ModContent.NPCType<MechanicalFly>(); // 40%概率
                    break;
                case 8:
                case 9:
                    npcType = ModContent.NPCType<HolyRelicDome>(); // 20%概率
                    break;
                default:
                    npcType = ModContent.NPCType<Guard>();
                    break;
            }

            // 生成位置（屏幕边缘附近，1-1.5倍屏幕尺寸）
            int screenWidth = Main.screenWidth;
            int screenHeight = Main.screenHeight;
            float distanceX = Main.rand.Next(screenWidth, (int)(1.5 * screenWidth));
            float distanceY = Main.rand.Next(screenHeight, (int)(1.5 * screenHeight));
            
            // 随机选择屏幕四边的某一侧
            int side = Main.rand.Next(4);
            Vector2 spawnPosition = Vector2.Zero;
            
            switch (side)
            {
                case 0: // 上侧
                    spawnPosition = new Vector2(
                        Main.LocalPlayer.Center.X + Main.rand.Next((int)-distanceX, (int)distanceX),
                        Main.LocalPlayer.Center.Y - distanceY);
                    break;
                case 1: // 右侧
                    spawnPosition = new Vector2(
                        Main.LocalPlayer.Center.X + distanceX,
                        Main.LocalPlayer.Center.Y + Main.rand.Next((int)-distanceY, (int)distanceY));
                    break;
                case 2: // 下侧
                    spawnPosition = new Vector2(
                        Main.LocalPlayer.Center.X + Main.rand.Next((int)-distanceX, (int)distanceX),
                        Main.LocalPlayer.Center.Y + distanceY);
                    break;
                case 3: // 左侧
                    spawnPosition = new Vector2(
                        Main.LocalPlayer.Center.X - distanceX,
                        Main.LocalPlayer.Center.Y + Main.rand.Next((int)-distanceY, (int)distanceY));
                    break;
            }
            
            // 检测生成点是否在开放区域（无方块阻挡）
            if (!Collision.SolidCollision(spawnPosition, 16, 16))
            {
                int npcIndex = NPC.NewNPC(null, (int)spawnPosition.X, (int)spawnPosition.Y, npcType);            }
        }
    }
}