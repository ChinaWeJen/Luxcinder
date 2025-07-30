using Microsoft.Xna.Framework;

namespace Luxcinder.Engine.Components.Test
{
    /// <summary>
    /// 简单的变换组件，用于测试ECS系统
    /// </summary>
    public class TransformComponent
    {
        /// <summary>
        /// 位置
        /// </summary>
        public Vector2 Position { get; set; }

        /// <summary>
        /// 旋转角度（弧度）
        /// </summary>
        public float Rotation { get; set; }

        /// <summary>
        /// 缩放
        /// </summary>
        public Vector2 Scale { get; set; }

        /// <summary>
        /// 构造函数
        /// </summary>
        /// <param name="position">初始位置</param>
        /// <param name="rotation">初始旋转</param>
        /// <param name="scale">初始缩放</param>
        public TransformComponent(Vector2 position = default, float rotation = 0f, Vector2? scale = null)
        {
            Position = position;
            Rotation = rotation;
            Scale = scale ?? Vector2.One;
        }

        /// <summary>
        /// 转换为字符串表示
        /// </summary>
        /// <returns>字符串表示</returns>
        public override string ToString()
        {
            return $"Transform[Pos:{Position}, Rot:{Rotation:F2}, Scale:{Scale}]";
        }
    }
}
