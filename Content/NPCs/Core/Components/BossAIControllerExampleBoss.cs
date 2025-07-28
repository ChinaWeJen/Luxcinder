using System;
using Luxcinder.Content.NPCs.Core.BossBase;
using Luxcinder.Content.NPCs.Core.Components;
using Luxcinder.Core.AI.FSM;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Core.Components
{
    /// <summary>
    /// 使用 BossAIControllerComponent 和 StateMachineComponent 的示例Boss类
    /// 展示如何在 BossBase 中集成AI控制器和状态机组件
    /// </summary>
    public class BossAIControllerExampleBoss : BossBase
    {
        private StateMachineComponent _stateMachine;
        private BossAIControllerComponent _aiController;

        public override void SetDefaults()
        {
            NPC.width = 80;
            NPC.height = 80;
            NPC.lifeMax = 2000;
            NPC.damage = 50;
            NPC.defense = 15;
            NPC.knockBackResist = 0f;
            NPC.noGravity = true;
            NPC.noTileCollide = false;
            NPC.HitSound = SoundID.NPCHit1;
            NPC.DeathSound = SoundID.NPCDeath1;
            NPC.aiStyle = -1; // 使用自定义AI
            NPC.boss = true; // 标记为Boss
        }

        public override void InitializeComponents()
        {
            base.InitializeComponents();

            // 1. 首先添加状态机组件
            _stateMachine = AddComponent<StateMachineComponent>();

            // 2. 注册状态到状态机
            _stateMachine.RegisterState(new SpawnState());
            _stateMachine.RegisterState(new Phase1State());
            _stateMachine.RegisterState(new Phase2State());
            _stateMachine.RegisterState(new DeathState());

            // 3. 设置初始状态
            _stateMachine.SetInitialState<SpawnState>();

            // 4. 最后添加AI控制器组件（它会自动获取状态机引用）
            _aiController = AddComponent<BossAIControllerComponent>();
        }

        public override void CustomAI()
        {
            // AI控制器和状态机会在组件的 AI() 方法中自动更新
            // 这里可以添加其他自定义逻辑，比如特殊效果、音效等
        }

        #region Boss状态类实现
        /// <summary>
        /// 生成状态：Boss刚生成时的初始化状态
        /// </summary>
        private class SpawnState : IState
        {
            private int _spawnTimer;
            private const int SpawnDuration = 120; // 2秒生成时间

            public void OnEnter(NPC npc)
            {
                _spawnTimer = 0;
                npc.velocity = Vector2.Zero;
                // 可以在这里添加生成特效
            }

            public void OnExit(NPC npc)
            {
                // 生成完成后的清理
            }

            public Type Update(NPC npc)
            {
                _spawnTimer++;

                // 生成动画逻辑（比如从地下升起）
                if (_spawnTimer < SpawnDuration)
                {
                    // 生成动画
                    return null; // 保持生成状态
                }

                // 生成完成，进入第一阶段
                return typeof(Phase1State);
            }
        }

        /// <summary>
        /// 第一阶段：Boss的基础攻击阶段
        /// </summary>
        private class Phase1State : IState
        {
            public void OnEnter(NPC npc)
            {
                // 进入第一阶段时的初始化
            }

            public void OnExit(NPC npc)
            {
                // 退出第一阶段时的清理
            }

            public Type Update(NPC npc)
            {
                var boss = npc.ModNPC as BossAIControllerExampleBoss;
                if (boss?.TargetPlayer == null)
                    return null;

                // 检查是否应该进入第二阶段
                if (npc.life <= npc.lifeMax * 0.5f)
                {
                    return typeof(Phase2State);
                }

                // 检查是否死亡
                if (npc.life <= 0)
                {
                    return typeof(DeathState);
                }

                // 第一阶段的AI逻辑
                var player = boss.TargetPlayer;
                Vector2 direction = (player.Center - npc.Center).SafeNormalize(Vector2.Zero);
                
                // 简单的追逐逻辑
                npc.velocity = direction * 2f;

                // 定期发射弹幕
                if (Main.GameUpdateCount % 60 == 0 && Main.netMode != NetmodeID.MultiplayerClient)
                {
                    Projectile.NewProjectile(
                        npc.GetSource_FromAI(),
                        npc.Center,
                        direction * 6f,
                        ProjectileID.EyeLaser,
                        npc.damage / 3,
                        0f,
                        Main.myPlayer
                    );
                }

                return null; // 保持第一阶段
            }
        }

        /// <summary>
        /// 第二阶段：Boss的强化攻击阶段
        /// </summary>
        private class Phase2State : IState
        {
            public void OnEnter(NPC npc)
            {
                // 进入第二阶段时的特效和初始化
                // 可以在这里添加阶段转换特效
            }

            public void OnExit(NPC npc)
            {
                // 退出第二阶段时的清理
            }

            public Type Update(NPC npc)
            {
                var boss = npc.ModNPC as BossAIControllerExampleBoss;
                if (boss?.TargetPlayer == null)
                    return null;

                // 检查是否死亡
                if (npc.life <= 0)
                {
                    return typeof(DeathState);
                }

                // 第二阶段的AI逻辑（更激进）
                var player = boss.TargetPlayer;
                Vector2 direction = (player.Center - npc.Center).SafeNormalize(Vector2.Zero);
                
                // 更快的移动速度
                npc.velocity = direction * 4f;

                // 更频繁的弹幕发射
                if (Main.GameUpdateCount % 30 == 0 && Main.netMode != NetmodeID.MultiplayerClient)
                {
                    // 发射多个弹幕
                    for (int i = 0; i < 3; i++)
                    {
                        Vector2 shootDirection = direction.RotatedBy(MathHelper.ToRadians(-20 + i * 20));
                        Projectile.NewProjectile(
                            npc.GetSource_FromAI(),
                            npc.Center,
                            shootDirection * 8f,
                            ProjectileID.EyeLaser,
                            npc.damage / 2,
                            0f,
                            Main.myPlayer
                        );
                    }
                }

                return null; // 保持第二阶段
            }
        }

        /// <summary>
        /// 死亡状态：Boss死亡时的处理
        /// </summary>
        private class DeathState : IState
        {
            private int _deathTimer;
            private const int DeathDuration = 180; // 3秒死亡动画

            public void OnEnter(NPC npc)
            {
                _deathTimer = 0;
                npc.velocity = Vector2.Zero;
                // 可以在这里添加死亡特效
            }

            public void OnExit(NPC npc)
            {
                // 死亡状态退出时的清理
            }

            public Type Update(NPC npc)
            {
                _deathTimer++;

                // 死亡动画逻辑
                if (_deathTimer >= DeathDuration)
                {
                    // 真正杀死NPC
                    npc.active = false;
                }

                return null; // 保持死亡状态直到NPC被移除
            }
        }
        #endregion
    }
}
