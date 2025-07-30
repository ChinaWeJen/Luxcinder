using Microsoft.Xna.Framework;
using Terraria;

namespace Luxcinder.Engine.Core.Systems
{
    /// <summary>
    /// NPC 系统标记接口
    ///
    /// 系统应该实现一个Update方法，其签名遵循以下约定：
    /// - 方法名必须是"Update"
    /// - 前两个参数必须是(NPC npc, GameTime gameTime)
    /// - 后续参数按RequiresAttribute中声明的组件类型顺序排列
    ///
    /// 示例：
    /// [Requires(typeof(AIComponent), typeof(MovementComponent))]
    /// public class MySystem : INpcSystem
    /// {
    ///     public void Update(NPC npc, GameTime gameTime, AIComponent ai, MovementComponent movement)
    ///     {
    ///         // 直接使用注入的组件，无需GetComponent调用
    ///     }
    /// }
    /// </summary>
    public interface INpcSystem
    {
        // 标记接口 - 不定义任何方法
        // 系统通过约定实现Update方法，由EngineSystem通过反射调用
    }
}
