using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Core.AI.FSM;

namespace Luxcinder.Content.NPCs.Bosses.NightmareCorruption
{
    public class GraspOfTrance : Content.NPCs.EnemyBase
    {
        private Player Target => Main.player[(int)NPC.ai[0]];
        private NPC Boss => Main.npc[(int)NPC.ai[1]];
        private StateMachine _stateMachine;

        public override void SetDefaults()
        {
            NPC.width = 40;
            NPC.height = 40;
            NPC.lifeMax = 500;
            NPC.damage = 30;
            NPC.defense = 10;
            NPC.knockBackResist = 0f;
            NPC.noGravity = true;
            NPC.noTileCollide = true;
            NPC.HitSound = SoundID.NPCHit1;
            NPC.DeathSound = SoundID.NPCDeath1;
            NPC.aiStyle = -1;
        }

        public override void InitializeComponents()
        {
            base.InitializeComponents();

            // 初始化状态机
            _stateMachine = new StateMachine(NPC);

            // 注册状态
            _stateMachine.RegisterState(new AscendingState());
            _stateMachine.RegisterState(new DescendingState());

            // 设置初始状态
            _stateMachine.SetInitialState<AscendingState>();
        }

        public override void CustomAI()
        {
            // 如果Boss或目标不存在，消失
            if (Target == null || !Target.active || Boss == null || !Boss.active)
            {
                NPC.active = false;
                return;
            }

            // 更新状态机
            _stateMachine?.Update();
        }

        #region 状态类
        /// <summary>
        /// 上升状态：向上冲刺直到到达目标高度
        /// </summary>
        private class AscendingState : IState
        {
            public void OnEnter(NPC npc)
            {
                // 进入上升状态时的初始化
            }

            public void OnExit(NPC npc)
            {
                // 退出上升状态时的清理
            }

            public Type Update(NPC npc)
            {
                var graspOfTrance = npc.ModNPC as GraspOfTrance;
                if (graspOfTrance?.Target == null)
                    return null;

                // 上冲行为
                npc.velocity = new Vector2(0, -10f);

                // 检查是否到达目标高度
                if (npc.Center.Y <= graspOfTrance.Target.Center.Y + 160)
                {
                    return typeof(DescendingState); // 切换到下降状态
                }

                return null; // 保持当前状态
            }
        }

        /// <summary>
        /// 下降状态：向下冲刺，如果距离过远则重新传送
        /// </summary>
        private class DescendingState : IState
        {
            public void OnEnter(NPC npc)
            {
                // 进入下降状态时的初始化
            }

            public void OnExit(NPC npc)
            {
                // 退出下降状态时的清理
            }

            public Type Update(NPC npc)
            {
                var graspOfTrance = npc.ModNPC as GraspOfTrance;
                if (graspOfTrance?.Target == null)
                    return null;

                // 下落行为
                npc.velocity = new Vector2(0, 10f);

                // 如果距离玩家大于1000像素，则重新传送并切换到上升状态
                if (Vector2.Distance(npc.Center, graspOfTrance.Target.Center) > 1000)
                {
                    if (Main.netMode != NetmodeID.Server)
                    {
                        npc.Center = new Vector2(graspOfTrance.Target.Center.X, graspOfTrance.Target.Center.Y + 1000);
                        npc.netUpdate = true; // 确保传送同步
                    }
                    return typeof(AscendingState); // 切换到上升状态
                }

                return null; // 保持当前状态
            }
        }
        #endregion
    }
}