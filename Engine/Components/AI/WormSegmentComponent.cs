using Luxcinder.Engine.Core.Components;
using Luxcinder.Engine.Systems.Animation;
using Microsoft.Xna.Framework;
using Terraria;

namespace Luxcinder.Engine.Systems.AI
{
    public class WormSegmentComponent : ComponentBase
    {
        /// <summary>
        /// The NPC instance this segment should follow.
        /// </summary>
        public NPC TargetToFollow { get; set; }

        /// <summary>
        /// 要跟随的目标NPC身上的骨骼名称（例如 "tail_socket"）
        /// </summary>
        public string TargetFollowBone { get; set; } = "root";

        /// <summary>
        /// 自身用于连接到目标的骨骼名称（例如 "head_socket"）
        /// </summary>
        public string SelfConnectBone { get; set; } = "root";

        public override void AI()
        {
            if (TargetToFollow == null || !TargetToFollow.active)
            {
                NPC.life = 0;
                NPC.HitEffect();
                NPC.checkDead();
                return;
            }

            // 获取目标和自身的动画组件
            var targetAnimation = (TargetToFollow.ModNPC as EnemyBase)?.GetComponent<SkeletalAnimationComponent>();
            var ownAnimation = (NPC.ModNPC as EnemyBase)?.GetComponent<SkeletalAnimationComponent>();

            // 如果任何一方没有动画组件，则退回至简单的中心点跟随
            if (targetAnimation == null || ownAnimation == null)
            {
                NPC.Center = TargetToFollow.Center;
                return;
            }

            // 获取目标骨骼的世界坐标和旋转
            Vector2 targetBoneWorldPos = targetAnimation.GetBoneWorldPosition(TargetFollowBone);
            float targetBoneWorldRot = targetAnimation.GetBoneWorldRotation(TargetFollowBone);

            // 设置自身的旋转以匹配目标骨骼的旋转
            NPC.rotation = targetBoneWorldRot;

            // 获取自身连接点相对于自身中心的局部偏移
            Vector2 ownBoneLocalPos = ownAnimation.GetBoneWorldPosition(SelfConnectBone) - NPC.Center;

            // 将自身的中心点设置到目标位置，并减去自身的偏移量（应用旋转）
            // 这样能确保自身的连接点精确地移动到目标骨骼的位置
            NPC.Center = targetBoneWorldPos - ownBoneLocalPos.RotatedBy(NPC.rotation);

            // 确保速度同步，这对于某些游戏逻辑可能很重要
            NPC.velocity = TargetToFollow.velocity;
        }
    }
}