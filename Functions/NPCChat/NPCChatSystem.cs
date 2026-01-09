using System;
using Luxcinder.Common.Lifecycle;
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

        // 距离检测参数
        private const float MAX_CHAT_DISTANCE = 400f; // 最大对话距离（像素）
        private const float CLOSE_DISTANCE = 500f; // 强制关闭距离（像素）

        public override void Load()
        {
            LuxLifecycle.TryInstallHook(
                "UI.NPCChat.On_Main.GUIChatDraw",
                () =>
                {
                    On_Main.GUIChatDraw += On_Main_GUIChatDraw;
                    return new ActionDisposable(() =>
                    {
                        try { On_Main.GUIChatDraw -= On_Main_GUIChatDraw; } catch { }
                    });
                },
                out _);
        }

        public override void Unload()
        {
            _chatUI = null;
            _wasActive = false;
        }

        public override void PostSetupContent()
        {
            _chatUI = new NPCDialogLayer();
        }

        public override void PostUpdateNPCs()
        {
            if (_chatUI == null)
                return;

            // 检测对话状态变化
            bool isInGameChat = (Main.npcChatText != "" || Main.LocalPlayer.sign != -1) && !Main.editChest;

            if (NPCChatAPI.IsActive && isInGameChat)
            {
                // 检测玩家与NPC的距离
                bool shouldCloseDueToDistance = false;
                if (NPCChatAPI.TargetNPC != null && Main.LocalPlayer != null)
                {
                    float distance = Vector2.Distance(NPCChatAPI.TargetNPC.Center, Main.LocalPlayer.Center);
                    if (distance > CLOSE_DISTANCE)
                    {
                        // 距离过远，强制关闭对话
                        shouldCloseDueToDistance = true;
                    }
                }

                if (shouldCloseDueToDistance)
                {
                    // 距离过远，关闭对话（带动画）
                    NPCChatAPI.Close();
                    _chatUI.Deactivate();
                    _wasActive = false;
                }
                else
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
            if (_chatUI == null)
            {
                orig(self);
                return;
            }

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
