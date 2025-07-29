using System;
using Luxcinder.Engine.Core.Components;
using Luxcinder.Engine.Systems.Animation;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.NightmareCorruption
{
    /// <summary>
    /// 恍惚之握 - 使用骨骼动画的召唤物
    /// </summary>
    public class DazedGrasp : EnemyBase
    {
        #region 组件引用
        private SkeletalAnimationComponent _skeletalAnimation;
        #endregion

        #region 私有字段
        private NPC _master; // 召唤者
        private Vector2 _targetPosition;
        private float _lifeTime = 0f;
        private const float MAX_LIFETIME = 10f; // 最大存活时间（秒）
        private bool _isAppearing = true;
        private bool _isDisappearing = false;
        #endregion

        #region tModLoader 生命周期
        public override void SetStaticDefaults()
        {
            Main.npcFrameCount[Type] = 1; // 骨骼动画不需要帧动画
        }

        public override void SetDefaults()
        {
            NPC.width = 64;
            NPC.height = 64;
            NPC.damage = 35;
            NPC.defense = 10;
            NPC.lifeMax = 200;
            NPC.HitSound = SoundID.NPCHit1;
            NPC.DeathSound = SoundID.NPCDeath1;
            NPC.value = 0f; // 召唤物不给奖励
            NPC.knockBackResist = 0.3f;
            NPC.aiStyle = -1; // 自定义 AI
            NPC.noGravity = true; // 浮空
            NPC.noTileCollide = true; // 穿墙
            NPC.alpha = 0;

            // 召唤物特性
            NPC.friendly = false;
        }

        public override void InitializeComponents()
        {
            base.InitializeComponents();

            // 添加骨骼动画组件
            _skeletalAnimation = AddComponent<SkeletalAnimationComponent>();

            // 加载骨骼动画资源
            LoadSkeletalAnimation();
        }

        public override void PostOnSpawn(IEntitySource source)
        {
            base.PostOnSpawn(source);

            // 播放出现动画
            if (_skeletalAnimation.IsLoaded)
            {
                _skeletalAnimation.Appear("appear");
                _isAppearing = true;
            }
        }
        #endregion

        #region 骨骼动画设置
        /// <summary>
        /// 加载骨骼动画资源
        /// </summary>
        private void LoadSkeletalAnimation()
        {
            try
            {
                // 注意：这里的路径需要根据实际的资源文件路径调整
                // 假设资源文件位于 Assets/Animations/DazedGrasp/ 目录下
                string atlasPath = "Assets/Animations/DazedGrasp/DazedGrasp.atlas";
                string skeletonPath = "Assets/Animations/DazedGrasp/DazedGrasp.json";

                bool loaded = _skeletalAnimation.Load(atlasPath, skeletonPath);

                if (loaded)
                {
                    // 设置初始属性
                    _skeletalAnimation.Scale = 1.0f;
                    _skeletalAnimation.AnimationSpeed = 1.0f;
                    _skeletalAnimation.DrawColor = Color.White;

                    Main.NewText("恍惚之握骨骼动画加载成功", Color.Green);
                }
                else
                {
                    Main.NewText("恍惚之握骨骼动画加载失败，使用默认渲染", Color.Yellow);
                }
            }
            catch (Exception ex)
            {
                Main.NewText($"加载恍惚之握动画时出错: {ex.Message}", Color.Red);
            }
        }
        #endregion

        #region AI 逻辑
        public override void CustomAI()
        {

            _lifeTime += 1f / 60f; // 假设60FPS

            // 检查召唤者是否还存在
            if (!IsValidMaster())
            {
                StartDisappearing();
                return;
            }

            // 检查生存时间
            if (_lifeTime > MAX_LIFETIME)
            {
                StartDisappearing();
                return;
            }

            // 根据状态执行不同的AI
            if (_isAppearing)
            {
                HandleAppearingState();
            }
            else if (_isDisappearing)
            {
                HandleDisappearingState();
            }
            else
            {
                HandleActiveState();
            }
        }

        /// <summary>
        /// 处理出现状态
        /// </summary>
        private void HandleAppearingState()
        {
            // 检查出现动画是否完成
            if (_skeletalAnimation.IsLoaded && _skeletalAnimation.CurrentAnimation != "appear")
            {
                _isAppearing = false;
                _skeletalAnimation.Play("idle", true);
            }

            // 简单的出现效果：从小到大
            float appearProgress = Math.Min(_lifeTime * 2f, 1f);
            _skeletalAnimation.Scale = appearProgress;
        }

        /// <summary>
        /// 处理活跃状态
        /// </summary>
        private void HandleActiveState()
        {
            // 简单的跟随逻辑
            if (_master != null)
            {
                Vector2 desiredPosition = _master.Center + new Vector2(
                    (float)Math.Sin(_lifeTime * 2f) * 100f,
                    (float)Math.Cos(_lifeTime * 1.5f) * 60f
                );

                Vector2 direction = desiredPosition - NPC.Center;
                float distance = direction.Length();

                if (distance > 50f)
                {
                    // 移动到目标位置
                    direction.Normalize();
                    NPC.velocity = direction * 3f;

                    // 播放移动动画
                    if (_skeletalAnimation.CurrentAnimation != "move")
                    {
                        _skeletalAnimation.Play("move", true);
                    }
                }
                else
                {
                    // 到达目标，减速
                    NPC.velocity *= 0.9f;

                    // 播放待机动画
                    if (_skeletalAnimation.CurrentAnimation != "idle")
                    {
                        _skeletalAnimation.Play("idle", true);
                    }
                }

                // 面向移动方向
                if (NPC.velocity.X != 0)
                {
                    _skeletalAnimation.Scale = NPC.velocity.X > 0 ? 1f : -1f;
                }
            }
        }

        /// <summary>
        /// 处理消失状态
        /// </summary>
        private void HandleDisappearingState()
        {
            // 播放消失动画
            if (_skeletalAnimation.CurrentAnimation != "disappear")
            {
                _skeletalAnimation.Disappear("disappear");
            }

            // 消失效果：逐渐变小
            float disappearProgress = Math.Max(1f - (_lifeTime - MAX_LIFETIME) * 3f, 0f);
            _skeletalAnimation.Scale = disappearProgress;

            // 完全消失后移除
            if (disappearProgress <= 0f)
            {
                NPC.active = false;
            }
        }

        /// <summary>
        /// 开始消失过程
        /// </summary>
        private void StartDisappearing()
        {
            if (!_isDisappearing)
            {
                _isDisappearing = true;
                _lifeTime = MAX_LIFETIME; // 重置时间用于消失计算
            }
        }

        /// <summary>
        /// 检查召唤者是否有效
        /// </summary>
        private bool IsValidMaster()
        {
            if (_master == null)
            {
                // 尝试找到召唤者（通常是 NightmareCorruption）
                for (int i = 0; i < Main.maxNPCs; i++)
                {
                    var npc = Main.npc[i];
                    if (npc.active && npc.type == ModContent.NPCType<NightmareCorruption>())
                    {
                        _master = npc;
                        break;
                    }
                }
            }

            return _master != null && _master.active;
        }
        #endregion

        #region 攻击逻辑
        /// <summary>
        /// 执行攻击
        /// </summary>
        /// <param name="target">攻击目标</param>
        public void PerformAttack(Entity target)
        {
            if (_skeletalAnimation.IsLoaded && target != null)
            {
                _skeletalAnimation.Attack(target, "attack");

                // 这里可以添加实际的攻击逻辑
                // 比如发射弹幕、造成伤害等
            }
        }
        #endregion

        #region 渲染
        public override void PostDrawHook(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
        {
            // 骨骼动画渲染由 SkeletalAnimationComponent 在其 PostDraw 方法中处理
            // 这里可以添加额外的渲染效果，比如光效、粒子等

            if (_isAppearing || _isDisappearing)
            {
                // 可以添加出现/消失的特效
                DrawAppearanceEffects(spriteBatch, screenPos, drawColor);
            }
        }

        /// <summary>
        /// 绘制出现/消失特效
        /// </summary>
        private void DrawAppearanceEffects(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
        {
            // 这里可以添加粒子效果、光晕等
            // 暂时留空，等待后续实现
        }

        public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
        {
            // 返回 false 阻止默认的精灵渲染，因为我们使用骨骼动画
            return false;
        }
        #endregion

        #region 工具方法
        /// <summary>
        /// 设置召唤者
        /// </summary>
        /// <param name="master">召唤者NPC</param>
        public void SetMaster(NPC master)
        {
            _master = master;
        }

        /// <summary>
        /// 获取当前动画名称
        /// </summary>
        public string GetCurrentAnimation()
        {
            return _skeletalAnimation?.CurrentAnimation ?? "";
        }

        /// <summary>
        /// 检查是否正在播放指定动画
        /// </summary>
        public bool IsPlayingAnimation(string animationName)
        {
            return _skeletalAnimation?.CurrentAnimation == animationName;
        }

        /// <summary>
        /// 获取指定类型的组件（公开方法供外部访问）
        /// </summary>
        /// <typeparam name="T">组件类型</typeparam>
        /// <returns>组件实例，如果不存在则返回null</returns>
        public new T GetComponent<T>() where T : class, IComponent
        {
            return base.GetComponent<T>();
        }
        #endregion
    }
}
