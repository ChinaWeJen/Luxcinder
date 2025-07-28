using System;
using Luxcinder.Content.NPCs.Core.Components;
using Luxcinder.Core.AI.FSM;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Core.Components
{
    /// <summary>
    /// 使用 StateMachineComponent 的示例敌人类
    /// 展示如何在 EnemyBase 中集成状态机组件
    /// </summary>
    public class StateMachineExampleEnemy : EnemyBase
    {
        private StateMachineComponent _stateMachine;

        public override void SetDefaults()
        {
            NPC.width = 40;
            NPC.height = 40;
            NPC.lifeMax = 200;
            NPC.damage = 25;
            NPC.defense = 5;
            NPC.knockBackResist = 0.5f;
            NPC.noGravity = true;
            NPC.noTileCollide = false;
            NPC.HitSound = SoundID.NPCHit1;
            NPC.DeathSound = SoundID.NPCDeath1;
            NPC.aiStyle = -1; // 使用自定义AI
        }

        public override void InitializeComponents()
        {
            base.InitializeComponents();

            // 添加状态机组件
            _stateMachine = AddComponent<StateMachineComponent>();

            // 注册状态
            _stateMachine.RegisterState(new IdleState());
            _stateMachine.RegisterState(new ChaseState());
            _stateMachine.RegisterState(new AttackState());

            // 设置初始状态
            _stateMachine.SetInitialState<IdleState>();
        }

        public override void CustomAI()
        {
            // 状态机会在组件的 AI() 方法中自动更新
            // 这里可以添加其他自定义逻辑
        }

        #region 状态类实现
        /// <summary>
        /// 空闲状态：敌人在原地等待，检测玩家
        /// </summary>
        private class IdleState : IState
        {
            public void OnEnter(NPC npc)
            {
                // 进入空闲状态时停止移动
                npc.velocity = Vector2.Zero;
            }

            public void OnExit(NPC npc)
            {
                // 退出空闲状态时的清理
            }

            public Type Update(NPC npc)
            {
                var enemy = npc.ModNPC as StateMachineExampleEnemy;
                if (enemy?.TargetPlayer == null)
                    return null;

                var player = enemy.TargetPlayer;
                float distanceToPlayer = Vector2.Distance(npc.Center, player.Center);

                // 如果玩家在检测范围内，切换到追逐状态
                if (distanceToPlayer < 300f)
                {
                    return typeof(ChaseState);
                }

                return null; // 保持空闲状态
            }
        }

        /// <summary>
        /// 追逐状态：敌人追逐玩家
        /// </summary>
        private class ChaseState : IState
        {
            public void OnEnter(NPC npc)
            {
                // 进入追逐状态时的初始化
            }

            public void OnExit(NPC npc)
            {
                // 退出追逐状态时的清理
            }

            public Type Update(NPC npc)
            {
                var enemy = npc.ModNPC as StateMachineExampleEnemy;
                if (enemy?.TargetPlayer == null)
                    return typeof(IdleState);

                var player = enemy.TargetPlayer;
                float distanceToPlayer = Vector2.Distance(npc.Center, player.Center);

                // 如果玩家太远，返回空闲状态
                if (distanceToPlayer > 500f)
                {
                    return typeof(IdleState);
                }

                // 如果足够接近，切换到攻击状态
                if (distanceToPlayer < 100f)
                {
                    return typeof(AttackState);
                }

                // 追逐玩家
                Vector2 direction = (player.Center - npc.Center).SafeNormalize(Vector2.Zero);
                npc.velocity = direction * 3f;

                return null; // 保持追逐状态
            }
        }

        /// <summary>
        /// 攻击状态：敌人攻击玩家
        /// </summary>
        private class AttackState : IState
        {
            private int _attackTimer;
            private const int AttackDuration = 60; // 1秒攻击时间

            public void OnEnter(NPC npc)
            {
                // 进入攻击状态时停止移动并重置计时器
                npc.velocity = Vector2.Zero;
                _attackTimer = 0;
            }

            public void OnExit(NPC npc)
            {
                // 退出攻击状态时的清理
                _attackTimer = 0;
            }

            public Type Update(NPC npc)
            {
                var enemy = npc.ModNPC as StateMachineExampleEnemy;
                if (enemy?.TargetPlayer == null)
                    return typeof(IdleState);

                var player = enemy.TargetPlayer;
                float distanceToPlayer = Vector2.Distance(npc.Center, player.Center);

                _attackTimer++;

                // 如果玩家太远，切换到追逐状态
                if (distanceToPlayer > 150f)
                {
                    return typeof(ChaseState);
                }

                // 执行攻击逻辑（这里只是示例，实际可以发射弹幕等）
                if (_attackTimer == 30) // 攻击中途
                {
                    // 这里可以添加攻击效果，比如发射弹幕
                    // 示例：向玩家方向发射弹幕
                    if (Main.netMode != NetmodeID.MultiplayerClient)
                    {
                        Vector2 direction = (player.Center - npc.Center).SafeNormalize(Vector2.Zero);
                        Projectile.NewProjectile(
                            npc.GetSource_FromAI(),
                            npc.Center,
                            direction * 8f,
                            ProjectileID.EyeLaser,
                            npc.damage / 2,
                            0f,
                            Main.myPlayer
                        );
                    }
                }

                // 攻击完成后返回追逐状态
                if (_attackTimer >= AttackDuration)
                {
                    return typeof(ChaseState);
                }

                return null; // 保持攻击状态
            }
        }
        #endregion
    }
}
