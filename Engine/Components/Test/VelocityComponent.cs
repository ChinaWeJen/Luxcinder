using Microsoft.Xna.Framework;

namespace Luxcinder.Engine.Components.Test
{
    /// <summary>
    /// 简单的速度组件，用于测试ECS系统
    /// </summary>
    public class VelocityComponent
    {
        /// <summary>
        /// 线性速度
        /// </summary>
        public Vector2 LinearVelocity { get; set; }

        /// <summary>
        /// 角速度（弧度/秒）
        /// </summary>
        public float AngularVelocity { get; set; }

        /// <summary>
        /// 构造函数
        /// </summary>
        /// <param name="linearVelocity">初始线性速度</param>
        /// <param name="angularVelocity">初始角速度</param>
        public VelocityComponent(Vector2 linearVelocity = default, float angularVelocity = 0f)
        {
            LinearVelocity = linearVelocity;
            AngularVelocity = angularVelocity;
        }

        /// <summary>
        /// 转换为字符串表示
        /// </summary>
        /// <returns>字符串表示</returns>
        public override string ToString()
        {
            return $"Velocity[Linear:{LinearVelocity}, Angular:{AngularVelocity:F2}]";
        }
    }
}
