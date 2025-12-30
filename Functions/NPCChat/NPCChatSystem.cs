using System;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Functions.NPCChat
{
    /// <summary>
    /// NPC 对话系统核心，处理对话渲染和交互
    /// </summary>
    internal class NPCChatSystem : ModSystem
    {
        private NPCDialogLayer _chatUI;
        private bool _wasActive;

        public override void Load()
        {
            On_Main.GUIChatDraw += On_Main_GUIChatDraw;
        }

        public override void PostSetupContent()
        {
            _chatUI = new NPCDialogLayer();
        }

        public override void PostUpdateNPCs()
        {
            // 检测对话状态变化
            bool isInGameChat = (Main.npcChatText != "" || Main.LocalPlayer.sign != -1) && !Main.editChest;

            if (NPCChatAPI.IsActive && isInGameChat)
            {
                // 同步 UI 页面数据
                var page = NPCChatPage.FromDialogueLine(NPCChatAPI.Current);
                if (page != null)
                {
                    _chatUI.SetPage(page);
                }

                // 处理用户输入
                int option = _chatUI.GetAndClearChosenOption();
                if (option != -1)
                {
                    if (NPCChatAPI.Current?.Options?.Count > 0)
                    {
                        NPCChatAPI.SelectOption(option);
                    }
                    else
                    {
                        NPCChatAPI.Next();
                    }
                }

                _wasActive = true;
            }
            else if (_wasActive && !NPCChatAPI.IsActive)
            {
                // 对话结束，清理 UI
                _chatUI.Deactivate();
                _wasActive = false;
            }
            else if (!isInGameChat && NPCChatAPI.IsActive)
            {
                // 游戏内对话被关闭，同步关闭 API
                NPCChatAPI.Close();
                _chatUI.Deactivate();
                _wasActive = false;
            }
        }

        private void On_Main_GUIChatDraw(On_Main.orig_GUIChatDraw orig, Main self)
        {
            // 如果使用自定义对话系统，替换原版 UI
            if (NPCChatAPI.IsActive && NPCChatAPI.TargetNPC != null)
            {
                _chatUI.Activate(NPCChatAPI.TargetNPC);
                _chatUI.Update(Main.gameTimeCache);
                _chatUI.Draw(Main.spriteBatch);
            }
            else
            {
                _chatUI.Deactivate();
                orig(self);
            }
        }
    }
}
