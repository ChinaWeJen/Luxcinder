using System;
using System.Collections.Generic;

namespace Luxcinder.Functions.NPCChat
{
    /// <summary>
    /// NPC 对话页面数据，用于 UI 渲染
    /// </summary>
    public class NPCChatPage
    {
        /// <summary>
        /// 页面显示的文本内容
        /// </summary>
        public string Text { get; set; }

        /// <summary>
        /// 页面可供选择的选项列表
        /// </summary>
        public List<string> Options { get; set; }

        /// <summary>
        /// 头像纹理路径
        /// </summary>
        public string AvatarTexturePath { get; set; }

        /// <summary>
        /// 头像纹理路径（动态）
        /// </summary>
        public Func<string> AvatarTexturePathFunc { get; set; }

        /// <summary>
        /// 是否立即显示，不使用打字机效果
        /// </summary>
        public bool ImmediateShow { get; set; }

        /// <summary>
        /// 打字机效果间隔（帧）
        /// </summary>
        public int TypewriterTypeInterval { get; set; } = 7;

        public NPCChatPage(string text, List<string> options, string avatarTexturePath = null)
        {
            Text = text;
            Options = options ?? new List<string>();
            AvatarTexturePath = avatarTexturePath;
            ImmediateShow = false;
        }

        /// <summary>
        /// 从 DialogueLine 创建页面数据
        /// </summary>
        public static NPCChatPage FromDialogueLine(DialogueLine line)
        {
            if (line == null)
                return null;

            var options = new List<string>();
            foreach (var opt in line.Options)
            {
                options.Add(opt?.Invoke());
            }

            var page = new NPCChatPage(
                line.Text?.Invoke() ?? "",
                options,
                line.AvatarPath
            );

            page.AvatarTexturePathFunc = line.AvatarPathFunc;
            return page;
        }
    }
}
