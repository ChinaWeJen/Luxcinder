using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using Luxcinder.Functions.NPCChat2.UI;

namespace Luxcinder.Functions.NPCChat2;

/// <summary>
/// NPC 对话系统 2.0 核心 ModSystem
/// </summary>
internal class NPCChatSystem2 : ModSystem
{
    private UI.DialogueUILayer _uiLayer;
    private bool _wasActive;

    // 距离检测
    private const float MaxChatDistance = 500f;

    public override void Load()
    {
        On_Main.GUIChatDraw += On_Main_GUIChatDraw;
    }

    public override void Unload()
    {
        On_Main.GUIChatDraw -= On_Main_GUIChatDraw;
    }

    public override void PostSetupContent()
    {
        _uiLayer = new UI.DialogueUILayer();
    }

    public override void UpdateUI(GameTime gameTime)
    {
        if (Runtime.DialogueAPI.IsActive && _uiLayer != null)
        {
            try
            {
                _uiLayer.Activate(); // 确保激活
            }
            catch { }

            var paragraph = Runtime.DialogueAPI.CurrentParagraph;
            if (paragraph != null)
                // UI 同步已移到 UpdateUI（避免段落切换时布局滞后一帧导致抖动）。

            _uiLayer.Update(gameTime);
        }
    }

    public override void PostUpdateNPCs()
    {
        bool isInGameChat = !string.IsNullOrEmpty(Main.npcChatText) && Main.LocalPlayer.sign == -1 && !Main.editChest;

        if (Runtime.DialogueAPI.IsActive && isInGameChat)
        {
            // 距离检测
            if (Runtime.DialogueAPI.TargetNPC != null && Main.LocalPlayer != null)
            {
                float distance = Vector2.Distance(Runtime.DialogueAPI.TargetNPC.Center, Main.LocalPlayer.Center);
                if (distance > MaxChatDistance)
                {
                    Runtime.DialogueAPI.Close();
                    _uiLayer.Deactivate();
                    _wasActive = false;
                    return;
                }
            }

            // 同步 UI
            var paragraph = Runtime.DialogueAPI.CurrentParagraph;
            if (paragraph != null)
            {
                _uiLayer.SetDialogue(paragraph, Runtime.DialogueAPI.CurrentLanguage);
            }

            // 处理用户输入
            int selectedOption = _uiLayer.GetAndClearSelectedOption();
            if (selectedOption != -1)
            {
                var options = Runtime.DialogueAPI.GetAvailableOptions();
                if (options.Count > 0)
                {
                    if ((uint)selectedOption < (uint)options.Count)
                    {
                        string spoken = options[selectedOption]?.Text?.Get(Runtime.DialogueAPI.CurrentLanguage) ?? "";
                        PlayerOptionSpeechPopupSystem.Show(Main.LocalPlayer, spoken);
                    }
                    Runtime.DialogueAPI.SelectOption(selectedOption);
                }
                else
                {
                    Runtime.DialogueAPI.Continue();
                }
            }

            _wasActive = true;
        }
        else if (_wasActive && !Runtime.DialogueAPI.IsActive)
        {
            // 对话结束
            _uiLayer.Deactivate();
            _wasActive = false;
        }
        else if (!isInGameChat && Runtime.DialogueAPI.IsActive)
        {
            // 游戏关闭了对话
            Runtime.DialogueAPI.Close();
            _uiLayer.Deactivate();
            _wasActive = false;
        }
    }

    private void On_Main_GUIChatDraw(On_Main.orig_GUIChatDraw orig, Main self)
    {
        if (Runtime.DialogueAPI.IsActive && Runtime.DialogueAPI.TargetNPC != null)
        {
            // 使用自定义 UI
            _uiLayer.Draw(Main.spriteBatch);
        }
        else
        {
            // 使用原版 UI
            _uiLayer.Deactivate();
            orig(self);
        }
    }
}
