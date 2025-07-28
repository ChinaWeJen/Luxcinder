
using Luxcinder.Core.BehaviorTree;
using Luxcinder.Core.Components;
using Microsoft.Xna.Framework;
using System;
using System.Collections.Generic;
using Terraria;
using Terraria.ID;

namespace Luxcinder.Content.NPCs
{
    public abstract partial class BossBase : EnemyBase
    {
        // Boss状态
        protected bool isActive = false;
        protected bool hasSummonedMinions = false;

        // 组件
        public MovementComponent Movement { get; private set; }
        public AnimationComponent Animation { get; private set; }
        public PhaseManagerComponent PhaseManager { get; private set; }
        public BehaviorTreeComponent BehaviorTree { get; private set; }

        // 注册所有阶段的行为（子类boss行为在这里编写）
        protected abstract void RegisterBehaviors();

        // 初始化组件
        public override void InitializeComponents()
        {
            base.InitializeComponents(); // 确保调用基类的方法
            Movement = AddComponent<MovementComponent>();
            Animation = AddComponent<AnimationComponent>();
            PhaseManager = AddComponent<PhaseManagerComponent>();
            BehaviorTree = AddComponent<BehaviorTreeComponent>();

            // 建立组件间通信：当阶段改变时，自动设置行为树的新根节点
            PhaseManager.OnPhaseChanged += (newPhase) =>
            {
                var newBehavior = PhaseManager.GetBehaviorForPhase(newPhase);
                BehaviorTree.SetBehavior(newBehavior);
            };
        }

        // 切换Boss阶段
        public virtual void ChangePhase(int newPhase)
        {
            PhaseManager?.ChangePhase(newPhase);
            OnPhaseChanged();
        }

        // 阶段切换时的自定义逻辑
        protected virtual void OnPhaseChanged() { }

        // 帧循环逻辑
        public override void AI()
        {
            // 首次激活检查
            if (!isActive && Main.netMode != NetmodeID.MultiplayerClient)
            {
                ActivateBoss();
            }

            // 调用基类的AI方法，这会更新所有组件（包括BehaviorTreeComponent）
            base.AI();

            HandleDespawn();
        }

        // boss出生时调用
        public virtual void ActivateBoss()
        {
            isActive = true;
            NPC.TargetClosest(true);
            NPC.netUpdate = true;

            // 初始动画速度
            Animation?.SetAnimationSpeed(3.0f);

            // 注册所有阶段的行为
            RegisterBehaviors();

            // 出生阶段
            ChangePhase(0);
        }



        // 防止Boss在玩家死亡后消失
        protected virtual void HandleDespawn()
        {
            if (TargetPlayer != null && TargetPlayer.dead)
            {
                NPC.TargetClosest(false);
                if (NPC.target < 0 || NPC.target >= Main.maxPlayers || Main.player[NPC.target].dead)
                {
                    NPC.velocity.Y += 0.1f;
                    if (NPC.timeLeft > 60)
                    {
                        NPC.timeLeft = 60;
                    }
                }
            }
        }

        // 动画帧更新逻辑
        public override void FindFrame(int frameHeight)
        {
            // 获取移动组件的速度信息并传递给动画组件
            Vector2 velocity = Movement?.Velocity ?? Vector2.Zero;
            Animation?.UpdateFrame(frameHeight, velocity);
        }
    }
}