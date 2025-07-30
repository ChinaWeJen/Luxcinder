using Luxcinder.Engine.Core.Components;
using Luxcinder.Engine.Systems.Animation.Renderer;
using Luxcinder.Engine.Systems.Animation.Renderer.DrawCommands;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Spine;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;
using CoreEntity = Luxcinder.Engine.Core.Entity;

namespace Luxcinder.Engine.Systems.Animation
{
    /// <summary>
    /// 骨骼动画组件，提供与 Spine 动画系统的完整接口
    /// </summary>
    public class SkeletalAnimationComponent : ComponentBase
    {
        #region 私有字段
        private Skeleton2D _skeleton2D;
        private SkeletonRenderer _renderer;
        private NaiveExecuter _commandExecuter;
        private bool _isLoaded = false;
        private string _currentAnimation = "";
        private bool _isLooping = false;
        private float _animationSpeed = 1f;
        private Vector2 _drawOffset = Vector2.Zero;
        private float _drawRotation = 0f;
        private Vector2? _drawOrigin = null;
        private Color _drawColor = Color.White;
        private float _scale = 1f;
        #endregion

        #region 公共属性
        /// <summary>
        /// 是否已加载骨骼动画资源
        /// </summary>
        public bool IsLoaded => _isLoaded;

        /// <summary>
        /// 当前播放的动画名称
        /// </summary>
        public string CurrentAnimation => _currentAnimation;

        /// <summary>
        /// 动画播放速度倍率
        /// </summary>
        public float AnimationSpeed
        {
            get => _animationSpeed;
            set
            {
                _animationSpeed = value;
                if (_skeleton2D?.AnimationState != null)
                {
                    _skeleton2D.AnimationState.TimeScale = value;
                }
            }
        }

        /// <summary>
        /// 绘制偏移量
        /// </summary>
        public Vector2 DrawOffset
        {
            get => _drawOffset;
            set
            {
                _drawOffset = value;
                if (_renderer != null)
                {
                    _renderer.DrawOffset = value;
                }
            }
        }

        /// <summary>
        /// 绘制旋转角度（弧度）
        /// </summary>
        public float DrawRotation
        {
            get => _drawRotation;
            set
            {
                _drawRotation = value;
                if (_renderer != null)
                {
                    _renderer.DrawRotation = value;
                }
            }
        }

        /// <summary>
        /// 绘制原点
        /// </summary>
        public Vector2? DrawOrigin
        {
            get => _drawOrigin;
            set
            {
                _drawOrigin = value;
                if (_renderer != null)
                {
                    _renderer.DrawOrigin = value;
                }
            }
        }

        /// <summary>
        /// 绘制颜色
        /// </summary>
        public Color DrawColor
        {
            get => _drawColor;
            set => _drawColor = value;
        }

        /// <summary>
        /// 缩放比例
        /// </summary>
        public float Scale
        {
            get => _scale;
            set
            {
                _scale = value;
                if (_skeleton2D?.Skeleton != null)
                {
                    _skeleton2D.Skeleton.ScaleX = value;
                    _skeleton2D.Skeleton.ScaleY = value;
                }
            }
        }

        /// <summary>
        /// 获取底层的 Skeleton2D 实例（高级用法）
        /// </summary>
        public Skeleton2D Skeleton2D => _skeleton2D;

        /// <summary>
        /// 获取底层的 SkeletonRenderer 实例（高级用法）
        /// </summary>
        public SkeletonRenderer Renderer => _renderer;
        #endregion

        #region 组件生命周期
        public override void Initialize(CoreEntity entity)
        {
            base.Initialize(entity);

            // 创建渲染器和执行器
            _renderer = new SkeletonRenderer();
            _renderer.PremultipliedAlpha = true;
            _renderer.UseEnvironmentLight = true;
            _commandExecuter = new NaiveExecuter();
        }

        public override void AI()
        {
            if (!_isLoaded || _skeleton2D == null)
                return;

            // 更新动画状态
            _skeleton2D.AnimationState.Update(1f / 60f); // 假设60FPS
            _skeleton2D.AnimationState.Apply(_skeleton2D.Skeleton);
            _skeleton2D.Skeleton.UpdateWorldTransform();

            // 同步位置到 NPC
            if (_skeleton2D.Skeleton != null)
            {
                _skeleton2D.Position = NPC.Center;
            }
        }
        #endregion

        #region 资源加载
        /// <summary>
        /// 加载 Spine 动画资源
        /// </summary>
        /// <param name="atlasPath">图集文件路径（相对于 Mod 根目录）</param>
        /// <param name="skeletonPath">骨骼数据文件路径（相对于 Mod 根目录）</param>
        /// <returns>是否加载成功</returns>
        public bool Load(string atlasPath, string skeletonPath)
        {
            try
            {
                var mod = ModContent.GetInstance<Luxcinder>();

                // 加载图集
                var atlasStream = mod.GetFileStream(atlasPath);

                var modTextureLoader = new Reader.ModTextureLoader(mod, atlasPath);
                var atlas = new Atlas(new System.IO.StreamReader(atlasStream), "", modTextureLoader);

                // 加载骨骼数据
                var skeletonStream = mod.GetFileStream(skeletonPath);
                SkeletonData skeletonData;

                if (skeletonPath.EndsWith(".json"))
                {
                    var json = new SkeletonJson(atlas);
                    skeletonData = json.ReadSkeletonData(new System.IO.StreamReader(skeletonStream));
                }
                else if (skeletonPath.EndsWith(".skel"))
                {
                    var binary = new SkeletonBinary(atlas);
                    skeletonData = binary.ReadSkeletonData(skeletonStream);
                }
                else
                {
                    throw new ArgumentException($"不支持的骨骼文件格式: {skeletonPath}");
                }

                // 创建骨骼实例
                var skeleton = new Skeleton(skeletonData);
                skeleton.SetSlotsToSetupPose();

                // 创建动画状态
                var stateData = new AnimationStateData(skeletonData);
                var animationState = new AnimationState(stateData);
                animationState.TimeScale = _animationSpeed;

                // 创建 Skeleton2D 包装器
                _skeleton2D = new Skeleton2D(skeleton, atlas, animationState);
                _skeleton2D.Position = NPC.Center;

                // 应用当前设置
                Scale = _scale;
                DrawOffset = _drawOffset;
                DrawRotation = _drawRotation;
                DrawOrigin = _drawOrigin;

                _isLoaded = true;
                return true;
            }
            catch (Exception ex)
            {
                Main.NewText($"加载骨骼动画失败: {ex.Message}", Color.Red);
                _isLoaded = false;
                return false;
            }
        }
        #endregion

        #region 动画控制
        /// <summary>
        /// 播放指定动画
        /// </summary>
        /// <param name="animationName">动画名称</param>
        /// <param name="loop">是否循环播放</param>
        /// <param name="trackIndex">动画轨道索引（默认为0）</param>
        /// <returns>是否播放成功</returns>
        public bool Play(string animationName, bool loop = true, int trackIndex = 0)
        {
            if (!_isLoaded || _skeleton2D?.AnimationState == null)
                return false;

            try
            {
                var trackEntry = _skeleton2D.AnimationState.SetAnimation(trackIndex, animationName, loop);
                if (trackEntry != null)
                {
                    _currentAnimation = animationName;
                    _isLooping = loop;
                    return true;
                }
            }
            catch (Exception ex)
            {
                Main.NewText($"播放动画失败: {ex.Message}", Color.Red);
            }

            return false;
        }

        /// <summary>
        /// 添加动画到队列
        /// </summary>
        /// <param name="animationName">动画名称</param>
        /// <param name="loop">是否循环播放</param>
        /// <param name="delay">延迟时间</param>
        /// <param name="trackIndex">动画轨道索引</param>
        /// <returns>是否添加成功</returns>
        public bool AddAnimation(string animationName, bool loop = false, float delay = 0f, int trackIndex = 0)
        {
            if (!_isLoaded || _skeleton2D?.AnimationState == null)
                return false;

            try
            {
                var trackEntry = _skeleton2D.AnimationState.AddAnimation(trackIndex, animationName, loop, delay);
                return trackEntry != null;
            }
            catch (Exception ex)
            {
                Main.NewText($"添加动画失败: {ex.Message}", Color.Red);
                return false;
            }
        }

        /// <summary>
        /// 停止指定轨道的动画
        /// </summary>
        /// <param name="trackIndex">动画轨道索引</param>
        public void Stop(int trackIndex = 0)
        {
            if (_isLoaded && _skeleton2D?.AnimationState != null)
            {
                _skeleton2D.AnimationState.SetEmptyAnimation(trackIndex, 0.2f);
                if (trackIndex == 0)
                {
                    _currentAnimation = "";
                }
            }
        }

        /// <summary>
        /// 停止所有动画
        /// </summary>
        public void StopAll()
        {
            if (_isLoaded && _skeleton2D?.AnimationState != null)
            {
                _skeleton2D.AnimationState.ClearTracks();
                _currentAnimation = "";
            }
        }
        #endregion

        #region AI 接口方法
        /// <summary>
        /// 移动到目标位置（带动画）
        /// </summary>
        /// <param name="targetPosition">目标位置</param>
        /// <param name="duration">移动持续时间</param>
        /// <param name="moveAnimation">移动动画名称（可选）</param>
        public void MoveTo(Vector2 targetPosition, float duration, string moveAnimation = "move")
        {
            if (!_isLoaded)
                return;

            // 播放移动动画
            if (!string.IsNullOrEmpty(moveAnimation))
            {
                Play(moveAnimation, true);
            }

            // 这里可以添加平滑移动逻辑
            // 暂时直接设置位置
            NPC.Center = targetPosition;
            if (_skeleton2D != null)
            {
                _skeleton2D.Position = targetPosition;
            }
        }

        /// <summary>
        /// 执行攻击动画
        /// </summary>
        /// <param name="target">攻击目标</param>
        /// <param name="attackAnimation">攻击动画名称</param>
        public void Attack(Terraria.Entity target, string attackAnimation = "attack")
        {
            if (!_isLoaded)
                return;

            // 面向目标
            if (target != null)
            {
                var direction = target.Center - NPC.Center;
                if (direction.X < 0)
                {
                    Scale = -Math.Abs(_scale); // 翻转
                }
                else
                {
                    Scale = Math.Abs(_scale);
                }
            }

            // 播放攻击动画
            Play(attackAnimation, false);
        }

        /// <summary>
        /// 播放出现动画
        /// </summary>
        /// <param name="appearAnimation">出现动画名称</param>
        public void Appear(string appearAnimation = "appear")
        {
            if (_isLoaded)
            {
                Play(appearAnimation, false);
            }
        }

        /// <summary>
        /// 播放消失动画
        /// </summary>
        /// <param name="disappearAnimation">消失动画名称</param>
        public void Disappear(string disappearAnimation = "disappear")
        {
            if (_isLoaded)
            {
                Play(disappearAnimation, false);
            }
        }
        #endregion

        #region 渲染方法
        public override void PostDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
        {
            if (!_isLoaded || _skeleton2D?.Skeleton == null || _renderer == null || _commandExecuter == null)
                return;

            // 我们的自定义渲染需要重置SpriteBatch
            spriteBatch.End();
            spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, SamplerState.LinearClamp, DepthStencilState.None, RasterizerState.CullNone, null, Main.GameViewMatrix.TransformationMatrix);

            // 计算骨骼在世界中的位置
            _skeleton2D.Position = NPC.Center;

            // 生成绘制指令
            var drawCommands = _renderer.Draw(_skeleton2D);

            // 执行绘制指令
            _commandExecuter.Execute(drawCommands, Main.graphics.GraphicsDevice);

            // 恢复SpriteBatch到tModLoader的默认状态
            spriteBatch.End();
            spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState, DepthStencilState.None, RasterizerState.CullNone, null, Main.GameViewMatrix.TransformationMatrix);
        }
        #endregion

        #region Bone/Attachment 查询
        /// <summary>
        /// 根据名称查找骨骼
        /// </summary>
        /// <param name="boneName">要查找的骨骼的名称</param>
        /// <returns>找到的骨骼实例，如果未找到则返回 null</returns>
        public Bone FindBone(string boneName)
        {
            if (!_isLoaded)
                return null;
            return _skeleton2D?.Skeleton.FindBone(boneName);
        }

        /// <summary>
        /// 获取骨骼在世界坐标中的位置
        /// </summary>
        public Vector2 GetBoneWorldPosition(string boneName)
        {
            var bone = FindBone(boneName);
            if (bone == null)
                return NPC.Center;
            return new Vector2(bone.WorldX, bone.WorldY);
        }

        /// <summary>
        /// 获取骨骼在世界坐标中的旋转（弧度）
        /// </summary>
        public float GetBoneWorldRotation(string boneName)
        {
            var bone = FindBone(boneName);
            if (bone == null)
                return NPC.rotation;
            return bone.WorldRotationX * MathHelper.Pi / 180f;
        }
        #endregion

        #region 清理资源
        public override void OnKill()
        {
            base.OnKill();

            // 清理资源
            _skeleton2D = null;
            _renderer = null;
            _isLoaded = false;
            _currentAnimation = "";
        }
        #endregion
    }
}
