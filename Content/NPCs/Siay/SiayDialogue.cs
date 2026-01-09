using System;
using System.Collections.Generic;
using Luxcinder.Functions.NPCChat;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Siay
{
    /// <summary>
    /// Siay NPC 对话逻辑
    /// </summary>
    public static partial class SiayDialogue
    {
        private const string NPCInternalName = Siay.NPCInternalName;

        internal const int DebugItemsPerPage = 5;

        public static int GetDebugTotalPages()
        {
            int totalPhases = Phases.Count;
            return totalPhases <= 0 ? 0 : (totalPhases + DebugItemsPerPage - 1) / DebugItemsPerPage;
        }

        // 建议将任务 ID 放在这里或单独的类，保持模块化
        public static class Missions
        {
            public const string Help = SiayMissions.Help;
            public const string Tower = SiayMissions.Tower;
            public const string Chase = SiayMissions.Chase;
            public const string Shimmer = SiayMissions.Shimmer;
        }

        private const string AvatarPath = "Luxcinder/Content/NPCs/Siay/SiayPortrait";

        private static string L(Mod mod, string key) => mod.GetLocalization($"{NPCInternalName}.Dialogue.{key}").Value;

        // 仅负责对话阶段缓存的释放；任务注册已迁移到 SiayMissionsSystem。
        public class SiayDialogueSystem : ModSystem
        {
            public override void OnModUnload() => _phases = null;
        }

        /// <summary>
        /// 根据任务状态构建对话
        /// </summary>
        public static DialogueLine BuildDialogue(Mod mod)
        {
            foreach (var phase in Phases)
            {
                if (phase.Condition())
                {
                    return phase.Builder(mod);
                }
            }
            return BuildIdle(mod);
        }

        /// <summary>
        /// 构建调试对话，分页显示所有对话阶段
        /// </summary>
        public static DialogueLine BuildDebugDialogue(Mod mod, int pageIndex)
        {
            // 计算分页
            int totalPhases = Phases.Count;
            int totalPages = GetDebugTotalPages();

            if (totalPages == 0)
                return new DialogueLine(() => "No dialogues found.", AvatarPath).OnEnd(NPCChatAPI.Close);

            // 防止 pageIndex 越界
            int normalizedPageIndex = pageIndex < 1 ? 1 : pageIndex;
            int currentPage = (normalizedPageIndex - 1) % totalPages;
            int startIndex = currentPage * DebugItemsPerPage;
            int count = Math.Min(DebugItemsPerPage, totalPhases - startIndex);

            // 构建选项
            var options = new List<Func<string>>();
            var actions = new List<Action>();

            for (int i = 0; i < count; i++)
            {
                int phaseIndex = startIndex + i;
                var phase = Phases[phaseIndex];

                options.Add(() => $"{phaseIndex}: {phase.Name}");
                actions.Add(() =>
                {
                    var dialogue = phase.Builder(mod);
                    NPCChatAPI.JumpTo(dialogue);
                });
            }

            return new DialogueLine(() => $"[Debug Mode] Page {currentPage + 1}/{totalPages} (Total: {totalPhases})", AvatarPath)
                .WithOptions(options.ToArray())
                .OnSelect(idx =>
                {
                    if (idx >= 0 && idx < actions.Count)
                    {
                        actions[idx]();
                    }
                });
        }
    }
}
