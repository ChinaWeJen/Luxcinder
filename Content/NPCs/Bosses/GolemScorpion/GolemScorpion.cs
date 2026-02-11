using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Content.Items.Mission;
using Luxcinder.Content.Tiles.Building.AncientDeepLightTeleportationGateA;
using Terraria.GameContent;

namespace Luxcinder.Content.NPCs.Bosses.GolemScorpion
{
    /// <summary>
    /// 石蝎子
    /// </summary>
    [AutoloadBossHead]
    public class GolemScorpion : ModNPC
    {
        #region 常量定义

        // 动画帧配置
        private const int SpawnFrameCount = 15;     // 出生动画帧数
        private const int IdleFrameCount = 5;       // 待机动画帧数
        private const int AttackFrameCount = 5;     // 攻击动画帧数
        private const int TotalFrameCount = SpawnFrameCount + IdleFrameCount + AttackFrameCount; // 总帧数

        // 动画起始帧索引
        private const int SpawnFrameStart = 0;
        private const int IdleFrameStart = SpawnFrameCount;
        private const int AttackFrameStart = SpawnFrameCount + IdleFrameCount;

        // 动画速度（每多少 tick 切换一帧）
        private const int SpawnAnimSpeed = 6;
        private const int IdleAnimSpeed = 10;
        private const int AttackAnimSpeed = 5;

        // 移动参数
        private const float MaxSpeed = 4f;              // 最大速度
        private const float Acceleration = 0.15f;       // 加速度
        private const float AttackSpeed = 8f;           // 攻击俯冲速度
        private const float AttackRange = 200f;         // 进入攻击状态的距离
        private const float IdleHoverRange = 300f;      // 悬停范围
        private const float VerticalOscillation = 0.5f; // 垂直振荡幅度

        #endregion

        #region 状态管理

        // 行为状态枚举
        private enum AIState
        {
            Spawning = 0,   // 出生动画
            Idle = 1,       // 待机/飞行
            Attacking = 2   // 攻击俯冲
        }

        // 当前状态（存储在 ai[0]）
        private AIState CurrentState
        {
            get => (AIState)NPC.ai[0];
            set => NPC.ai[0] = (float)value;
        }

        // 状态计时器（存储在 ai[1]）
        private float StateTimer
        {
            get => NPC.ai[1];
            set => NPC.ai[1] = value;
        }

        // 攻击冷却（存储在 ai[2]）
        private float AttackCooldown
        {
            get => NPC.ai[2];
            set => NPC.ai[2] = value;
        }

        // 振荡相位（存储在 ai[3]）
        private float OscillationPhase
        {
            get => NPC.ai[3];
            set => NPC.ai[3] = value;
        }

        #endregion

        public override void SetStaticDefaults()
        {
            Main.npcFrameCount[Type] = TotalFrameCount;
            NPCID.Sets.DangerDetectRange[Type] = 400;
        }

        public override void OnSpawn(Terraria.DataStructures.IEntitySource source)
        {
            // 初始生成时从下方偏移并透明开始
            const float riseOffset = 48f; // 像素，从下方升起的距离
                                          // 记录起始与目标 Y 到 localAI，避免覆盖 ai 数组
            NPC.position.Y += riseOffset;
            NPC.localAI[0] = NPC.position.Y; // startY
            NPC.localAI[1] = NPC.position.Y - riseOffset; // targetY

            CurrentState = AIState.Spawning;
            StateTimer = 0f;
            NPC.alpha = 255; // 完全透明
            NPC.netUpdate = true;
        }

        public override void SetDefaults()
        {
            NPC.width = 76;
            NPC.height = 136;
            DrawOffsetY = 34; // 为了适配贴图留白
            NPC.damage = 8;
            NPC.defense = 10;
            NPC.lifeMax = 130;
            NPC.HitSound = SoundID.NPCHit5;
            NPC.DeathSound = SoundID.NPCDeath7;
            NPC.value = 0f;
            NPC.knockBackResist = 0.3f;
            NPC.aiStyle = -1;
            NPC.noGravity = true;       // 蝙蝠飞行，无重力
            NPC.noTileCollide = false;  // 不穿墙

            NPC.boss = true;
        }

        public override void AI()
        {
            // 确保有目标
            if (!NPC.HasValidTarget)
            {
                NPC.TargetClosest(true);
            }

            Player target = Main.player[NPC.target];

            switch (CurrentState)
            {
                case AIState.Spawning:
                    AI_Spawning();
                    break;
                case AIState.Idle:
                    AI_Idle(target);
                    break;
                case AIState.Attacking:
                    AI_Attacking(target);
                    break;
            }

            // 更新朝向（根据水平速度）
            if (NPC.velocity.X > 0.1f)
                NPC.spriteDirection = 1;
            else if (NPC.velocity.X < -0.1f)
                NPC.spriteDirection = -1;
        }

        /// <summary>
        /// 出生状态 AI - 播放出生动画后进入待机
        /// </summary>
        private void AI_Spawning()
        {
            // 使用 localAI 存储的起始/目标 Y，实现从下方向上升和透明度渐变
            float totalTicks = SpawnFrameCount * SpawnAnimSpeed;
            StateTimer++;
            float t = MathHelper.Clamp(StateTimer / totalTicks, 0f, 1f);
            // 平滑插值（缓出）
            float smooth = 1f - (1f - t) * (1f - t);

            float startY = NPC.localAI[0];
            float targetY = NPC.localAI[1];
            NPC.position.Y = MathHelper.Lerp(startY, targetY, smooth);

            // alpha 从 255 变到 0
            NPC.alpha = (int)MathHelper.Lerp(255f, 0f, smooth);

            if (t >= 1f)
            {
                CurrentState = AIState.Idle;
                StateTimer = 0f;
                NPC.alpha = 0;
                NPC.netUpdate = true;
            }
        }

        /// <summary>
        /// 待机状态 AI - 像蝙蝠一样飞行追踪玩家
        /// </summary>
        private void AI_Idle(Player target)
        {
            StateTimer++;
            OscillationPhase += 0.05f; // 振荡相位递增

            // 计算到玩家的方向
            Vector2 toPlayer = target.Center - NPC.Center;
            float distance = toPlayer.Length();

            // 蝙蝠式飞行：向玩家方向加速，并带有上下振荡
            if (distance > 50f)
            {
                Vector2 direction = toPlayer.SafeNormalize(Vector2.Zero);

                // 添加垂直振荡模拟蝙蝠飞行姿态
                float verticalOffset = (float)System.Math.Sin(OscillationPhase) * VerticalOscillation;
                direction.Y += verticalOffset;

                // 渐进加速
                NPC.velocity += direction * Acceleration;

                // 限制最大速度
                if (NPC.velocity.Length() > MaxSpeed)
                {
                    NPC.velocity = NPC.velocity.SafeNormalize(Vector2.Zero) * MaxSpeed;
                }
            }

            // 冷却递减
            if (AttackCooldown > 0)
                AttackCooldown--;

            // 进入攻击范围且冷却完毕时，切换到攻击状态
            if (distance < AttackRange && AttackCooldown <= 0)
            {
                CurrentState = AIState.Attacking;
                StateTimer = 0;

                // 设置攻击方向
                Vector2 attackDir = toPlayer.SafeNormalize(Vector2.Zero);
                NPC.velocity = attackDir * AttackSpeed;

                NPC.netUpdate = true;
            }
        }

        /// <summary>
        /// 攻击状态 AI - 俯冲攻击
        /// </summary>
        private void AI_Attacking(Player target)
        {
            StateTimer++;

            // 攻击动画播放完毕或超时后返回待机
            if (StateTimer >= AttackFrameCount * AttackAnimSpeed * 2)
            {
                CurrentState = AIState.Idle;
                StateTimer = 0;
                AttackCooldown = 120; // 2秒冷却
                NPC.netUpdate = true;
            }

            // 攻击过程中逐渐减速
            NPC.velocity *= 0.98f;
        }

        public override void FindFrame(int frameHeight)
        {
            int frameIndex;

            switch (CurrentState)
            {
                case AIState.Spawning:
                    // 出生动画
                    int spawnFrame = (int)(StateTimer / SpawnAnimSpeed);
                    frameIndex = SpawnFrameStart + System.Math.Clamp(spawnFrame, 0, SpawnFrameCount - 1);
                    break;

                case AIState.Idle:
                    // 待机动画
                    NPC.frameCounter++;
                    if (NPC.frameCounter >= IdleAnimSpeed)
                    {
                        NPC.frameCounter = 0;
                    }
                    int idleFrame = (int)(StateTimer / IdleAnimSpeed) % IdleFrameCount;
                    frameIndex = IdleFrameStart + idleFrame;
                    break;

                case AIState.Attacking:
                    // 攻击动画
                    int attackFrame = (int)(StateTimer / AttackAnimSpeed);
                    frameIndex = AttackFrameStart + System.Math.Clamp(attackFrame, 0, AttackFrameCount - 1);
                    break;

                default:
                    frameIndex = IdleFrameStart;
                    break;
            }

            NPC.frame.Y = frameIndex * frameHeight;
        }

        public override void OnKill()
        {
            // 死亡时必定掉落奇怪的石头物品
            Item.NewItem(NPC.GetSource_Death(), NPC.getRect(), ModContent.ItemType<StrangeStone>());
            // 标记世界已首次击败该 NPC（仅需在服务器或单机上设置并在服务器端推送 WorldData）
            LuxcinderWorld.strangeStoneDefeated = true;
            if (Main.netMode == NetmodeID.Server)
            {
                NetMessage.SendData(MessageID.WorldData);
            }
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
            if (NPC.AnyNPCs(ModContent.NPCType<GolemScorpion>()))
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
            int tileType = ModContent.TileType<AncientDeepLightTeleportationGate_Broken>();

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
                ModContent.NPCType<GolemScorpion>()
            );

            if (Main.netMode == NetmodeID.Server && npcIndex < Main.maxNPCs)
            {
                NetMessage.SendData(MessageID.SyncNPC, -1, -1, null, npcIndex);
            }
        }
    }
}
