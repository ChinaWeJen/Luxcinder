using Microsoft.Xna.Framework;
using Terraria;

namespace Luxcinder.Engine.Core.Systems
{
    /// <summary>
    /// NPC 系统接口，定义了所有 NPC 系统的通用行为
    /// </summary>
    public interface INpcSystem
    {
        /// <summary>
        /// 更新 NPC 系统
        /// </summary>
        /// <param name="npc">要更新的 NPC</param>
        /// <param name="gameTime">游戏时间</param>
        void Update(NPC npc, GameTime gameTime);
    }
}
