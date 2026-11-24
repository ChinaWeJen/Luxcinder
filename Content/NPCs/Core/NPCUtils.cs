using System;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs
{
    internal class NPCUtils
    {
        internal static void RetireIfAuthoritative(NPC npc)
        {
            npc.velocity = Microsoft.Xna.Framework.Vector2.Zero;
            npc.Opacity = 0f;
            if (Main.netMode == NetmodeID.MultiplayerClient)
                return;

            npc.active = false;
            ForceSyncNPC(npc.whoAmI);
        }

        /// <summary>
        /// 强制同步 NPC 数据（仅服务器端）
        /// </summary>
        /// <param name="npcId">NPC 的索引 (whoAmI)</param>
        public static void ForceSyncNPC(int npcId)
        {
            if (Main.netMode == NetmodeID.Server)
            {
                NetMessage.SendData(MessageID.SyncNPC, -1, -1, null, npcId);
            }
        }

        /// <summary>
        /// 执行操作并强制同步 NPC 数据
        /// </summary>
        /// <param name="npcId">NPC 的索引 (whoAmI)</param>
        /// <param name="action">要执行的操作（例如改变状态）</param>
        public static void ForceSyncNPCWithAction(int npcId, Action action)
        {
            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                action();
            }

            if (Main.netMode == NetmodeID.Server)
            {
                NetMessage.SendData(MessageID.SyncNPC, -1, -1, null, npcId);
            }
        }

        /// <summary>
        /// 如果没有目标则寻找最近的玩家
        /// </summary>
        /// <param name="npc">NPC 实例</param>
        /// <param name="faceTarget">是否面向目标</param>
        public static void TargetIfRequired(ModNPC npc, bool faceTarget = false)
        {
            if (!npc.NPC.HasValidTarget)
            {
                npc.NPC.TargetClosest(faceTarget);
            }
        }

        /// <summary>
        /// 获取目标玩家实例
        /// </summary>
        /// <param name="target">目标索引 (NPC.target)</param>
        /// <returns>玩家实例，如果无效则返回 null</returns>
        public static Player GetTargetPlayer(int target)
        {
            if ((uint)target >= Main.maxPlayers)
                return null;

            Player player = Main.player[target];
            return player != null && player.active && !player.dead ? player : null;
        }

        /// <summary>
        /// 播放声音（防止服务器端播放导致的问题）
        /// </summary>
        /// <param name="npc">NPC 实例</param>
        /// <param name="sound">声音样式</param>
        public static void PlaySound(ModNPC npc, SoundStyle sound)
        {
            if (Main.netMode != NetmodeID.Server)
            {
                SoundEngine.PlaySound(sound, npc.NPC.Center);
            }
        }

        public static int CalculateProjectileDamage(int normalMode, int expertMode, int masterMode)
        {
            if (Main.masterMode)
            {
                return masterMode / 6;
            }
            else if (Main.expertMode)
            {
                return expertMode / 4;
            }
            else
            {
                return normalMode / 2;
            }
        }

        /// <summary>
        /// 按难度直接取绝对值（与 <see cref="CalculateProjectileDamage"/> 的「接触伤害换算」不同，
        /// 这里传进去的就是最终伤害）。用于设计案钉死的 30/45/60 这类数字。
        /// </summary>
        public static int DifficultyValue(int classic, int expert, int master)
        {
            if (Main.masterMode)
                return master;

            return Main.expertMode ? expert : classic;
        }
    }
}
