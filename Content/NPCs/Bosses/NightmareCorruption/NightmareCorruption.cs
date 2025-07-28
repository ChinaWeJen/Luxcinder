using System.Configuration;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Luxcinder.Core.DataStructures;

namespace Luxcinder.Content.NPCs.Bosses.NightmareCorruption
{
    [AutoloadBossHead]
    public partial class NightmareCorruption : BossBase
    {
        // 伤害阈值和召唤计数器
        private int damageTaken = 0;
        private int healthThreshold = 0;

        public override void SetDefaults()
        {
            Music = MusicLoader.GetMusicSlot(Mod, "Assets/Music/Boss/Blood/FoulAbyssEcho");
            NPC.width = 242;
            NPC.height = 192;
            NPC.lifeMax = 13100;
            NPC.damage = 52;
            NPC.defense = 10;
            NPC.knockBackResist = 0f;
            NPC.value = Item.buyPrice(0, 3, 0, 0);
            NPC.boss = true;
            NPC.noGravity = true;
            NPC.noTileCollide = true;
            NPC.netAlways = true;
            NPC.aiStyle = -1;

            // 注意：在实际项目中，应该在Mod.Load()中预加载这些SoundStyle资源
            // 而不是在SetDefaults中创建新实例
            NPC.HitSound = new SoundStyle("Luxcinder/Assets/Sounds/Custom/NightmareCorruptionHurt");
            NPC.DeathSound = new SoundStyle("Luxcinder/Assets/Sounds/Custom/NightmareCorruptionDead");

            Main.npcFrameCount[NPC.type] = 4;

            Music = MusicLoader.GetMusicSlot(Mod, "Assets/Music/FoulAbyssEcho");
        }

        protected override void InitializePhases()
        {
            // 出生阶段 (Phase 0)
            var spawnPhase = new BossPhase(0, "Spawn Phase");
            spawnPhase.DefaultBehavior = () => CreateSpawnBehavior();
            spawnPhase.TransitionCondition = (npc) => 1; // 自动转换到阶段1
            spawnPhase.MinDurationSeconds = 3f; // 最少持续3秒
            Phases.Add(spawnPhase);

            // 第一阶段 (Phase 1)
            var phase1 = new BossPhase(1, "Phase 1");
            phase1.DefaultBehavior = () => CreateIdleBehavior();
            phase1.TransitionCondition = (npc) => npc.life <= npc.lifeMax * 0.5f ? 2 : -1;
            phase1.SelectionStrategy = AttackSelectionStrategy.WeightedRandom;

            // 添加第一阶段的攻击模式
            phase1.AddAttacks(
                AttackPattern.CreateWeighted("shoot_toward_player", () => ShootTowardPlayer(), 2.0f, 2f),
                AttackPattern.CreateWeighted("rush_with_buildup", () => RushTowardsWithBuildUp(), 1.5f, 4f),
                AttackPattern.CreateWeighted("spiral_attack", () => SpiralAttack(), 1.0f, 3f)
            );
            Phases.Add(phase1);

            // 第二阶段 (Phase 2)
            var phase2 = new BossPhase(2, "Phase 2");
            phase2.DefaultBehavior = () => CreatePhase2IdleBehavior();
            phase2.TransitionCondition = (npc) => -1; // 不转换，直到死亡
            phase2.SelectionStrategy = AttackSelectionStrategy.WeightedRandom;
            phase2.OnEnterPhase = (npc) =>
            {
                // 进入二阶段时的特殊设置
                string message = Language.GetTextValue("Mods.Luxcinder.Content.NPCs.Bosses.NightmareCorruption.Dialogue.Phase2");
                Main.NewText(message, Color.Purple);
                npc.noGravity = false; // 二阶段受重力影响
                npc.noTileCollide = false; // 二阶段有碰撞
            };

            // 添加第二阶段的攻击模式
            phase2.AddAttacks(
                AttackPattern.CreateWeighted("enhanced_shoot", () => EnhancedShootTowardPlayer(), 2.5f, 1.5f),
                AttackPattern.CreateWeighted("ground_slam", () => GroundSlamAttack(), 2.0f, 5f),
                AttackPattern.CreateWeighted("corruption_wave", () => CorruptionWaveAttack(), 1.5f, 6f)
            );
            Phases.Add(phase2);
        }


        public override void AI()
        {
            if (NPC.life <= 1 && !NPC.dontTakeDamage)
            {
                NPC.dontTakeDamage = true;
                HandleDeathAnimation();
                return;
            }

            // 调用基类AI（包含状态机更新）
            base.AI();
        }

        public override void ActivateBoss()
        {
            NPC.Center = TargetPlayer.position + new Vector2(0, -200);
            base.ActivateBoss();
        }

        public override void OnHitByItem(Player player, Item item, NPC.HitInfo hit, int damageDone)
        {
            damageTaken += damageDone;
            CheckGraspOfTranceTrigger();
            base.OnHitByItem(player, item, hit, damageDone);
            PlaySound(new SoundStyle("Luxcinder/Assets/Sounds/Custom/NightmareCorruptionHurt"));
        }

        public override void OnHitByProjectile(Projectile projectile, NPC.HitInfo hit, int damageDone)
        {
            damageTaken += damageDone;
            CheckGraspOfTranceTrigger();
            base.OnHitByProjectile(projectile, hit, damageDone);
            PlaySound(new SoundStyle("Luxcinder/Assets/Sounds/Custom/NightmareCorruptionHurt"));
        }

        private void CheckGraspOfTranceTrigger()
        {
            // 每损失10%生命值触发
            int currentThreshold = NPC.lifeMax - NPC.life;
            if (currentThreshold - healthThreshold >= NPC.lifeMax / 10)
            {
                healthThreshold = currentThreshold;
                TriggerGraspOfTrance();
            }
        }

        private void TriggerGraspOfTrance()
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
                return;

            // 网络同步：使用确定性的随机数生成
            var spawnRandom = new System.Random(NPC.whoAmI + (int)_gameTime);

            for (int i = 0; i < 2; i++)
            {  // 双召唤增强
                Vector2 spawnPos = TargetPlayer.Center + new Vector2(
                    spawnRandom.Next(-100, 100), 1000);

                int npcID = NPC.NewNPC(NPC.GetSource_FromAI(),
                    (int)spawnPos.X, (int)spawnPos.Y,
                    ModContent.NPCType<GraspOfTrance>());

                if (npcID < Main.maxNPCs)
                {
                    NPC graspNpc = Main.npc[npcID];
                    graspNpc.ai[0] = TargetPlayer.whoAmI;
                    graspNpc.ai[1] = NPC.whoAmI;
                    graspNpc.netUpdate = true; // 确保网络同步
                }
            }
        }

        public override void OnKill()
        {
            // 掉落物品
            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                Item.NewItem(NPC.GetSource_Loot(), NPC.getRect(), ModContent.ItemType<Items.Drops.NightmareEssence>(), 10);
            }
        }

        private void HandleDeathAnimation()
        {
            // 死亡动画逻辑
            if (NPC.position.Y < Main.worldSurface * 16)
            {
                // 自由落体至地面
                NPC.velocity.Y += 0.5f;
                if (NPC.collideY)
                {
                    // 触发爆炸效果
                    for (int i = 0; i < 20; i++)
                    {
                        Dust.NewDust(NPC.position, NPC.width, NPC.height, DustID.Corruption,
                            Main.rand.NextFloat(-5, 5), Main.rand.NextFloat(-5, 5), 0, default, 3f);
                    }

                    // 播放死亡音效
                    PlaySound(SoundID.NPCDeath1);

                    // 生成尸体
                    if (Main.netMode != NetmodeID.MultiplayerClient)
                    {
                        NPC.NewNPC(NPC.GetSource_FromAI(), (int)NPC.Center.X, (int)NPC.Center.Y,
                            ModContent.NPCType<NightmareCorruptionCorpse>());
                    }
                }
            }
            else
            {
                // 虚影抖动
                NPC.position.X += Main.rand.NextFloat(-5, 5);
                NPC.position.Y += Main.rand.NextFloat(-5, 5);

                // 明度降低
                NPC.alpha += 5;
                if (NPC.alpha >= 255)
                {
                    // 本体消失
                    NPC.active = false;
                }
            }
        }
    }
}