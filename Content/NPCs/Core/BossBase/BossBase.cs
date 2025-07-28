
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
        // 阶段管理
        protected int currentPhase = 0;
        protected Dictionary<int, Node> phaseBehaviors = new Dictionary<int, Node>();

        // Boss状态
        protected bool isActive = false;
        protected bool hasSummonedMinions = false;

        // 组件
        public MovementComponent Movement { get; private set; }



        // 动画相关
        protected float animationSpeedMultiplier = 1.0f; // 动画速度
        protected Vector2 _shakeOffset = Vector2.Zero;  // 用于抖动的位置偏移量

        // 行为树
        protected Node BehaviorTree;

        // 创建行为树（子类boss行为在这里编写）
        protected abstract void CreateBehaviorTree();

        // 初始化组件
        public override void InitializeComponents()
        {
            base.InitializeComponents(); // 确保调用基类的方法
            Movement = AddComponent<MovementComponent>();
            // ... 将来在这里添加其他组件
        }

        // 切换Boss阶段
        public virtual void ChangePhase(int newPhase)
        {
            if (phaseBehaviors.TryGetValue(newPhase, out Node newBehavior))
            {
                Main.NewText($"阶段切换: {currentPhase} -> {newPhase}");
                currentPhase = newPhase;
                BehaviorTree = newBehavior;
                OnPhaseChanged();
            }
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

            // 调用基类的AI方法，这会更新所有组件（包括MovementComponent）
            base.AI();

            BehaviorTree?.Evaluate();

            UpdateAnimationSpeed();

            HandleDespawn();
        }

        // boss出生时调用
        public virtual void ActivateBoss()
        {
            isActive = true;
            NPC.TargetClosest(true);
            NPC.netUpdate = true;

            // 初始动画速度
            animationSpeedMultiplier = 3.0f;

            // 创造行为树
            CreateBehaviorTree();

            // 出生阶段
            ChangePhase(0);
        }

        // 更新动画速度
        private void UpdateAnimationSpeed()
        {
            if (animationSpeedMultiplier > 1.0f)
            {
                animationSpeedMultiplier -=
                    0.05f * (float)Main.gameTimeCache.ElapsedGameTime.TotalSeconds * 60f;
                if (animationSpeedMultiplier < 1.0f)
                    animationSpeedMultiplier = 1.0f;
            }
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

        // 倾斜动画相关逻辑
        public override void FindFrame(int frameHeight)
        {
            // 使用低通滤波平滑旋转角度
            float maxTiltAngle = MathHelper.ToRadians(30);
            float tiltFactor = 0.001f;
            float smoothingFactor = 0.1f; // 平滑因子，值越大过渡越平滑

            // 使用 MovementComponent 的速度
            Vector2 velocity = Movement?.Velocity ?? Vector2.Zero;

            if (velocity.X != 0)
            {
                float tiltDirection = Math.Sign(velocity.X);
                float tiltMagnitude = Math.Min(Math.Abs(velocity.X) * tiltFactor, 1f);
                float targetRotation = tiltDirection * MathHelper.Lerp(0, maxTiltAngle, tiltMagnitude);

                // 使用线性插值平滑过渡
                NPC.rotation = MathHelper.Lerp(NPC.rotation, targetRotation, smoothingFactor);
            }
            else
            {
                // 平滑回归到0度
                NPC.rotation = MathHelper.Lerp(NPC.rotation, 0f, smoothingFactor);
            }

            NPC.spriteDirection = velocity.X > 0 ? 1 : -1;

            NPC.frameCounter += animationSpeedMultiplier;
            if (NPC.frameCounter >= 10f)
            {
                NPC.frameCounter = 0f;
                NPC.frame.Y = (NPC.frame.Y + frameHeight) %
                             (Main.npcFrameCount[NPC.type] * frameHeight);
            }
        }
    }
}