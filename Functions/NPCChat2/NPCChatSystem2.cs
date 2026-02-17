using Luxcinder.Functions.NPCChat2.UI;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Functions.NPCChat2;

/// <summary>
/// NPC 对话系统 2.0 核心 ModSystem
/// </summary>
internal class NPCChatSystem2 : ModSystem
{
    private DialogueUILayer _uiLayer;
    private bool _wasActive;
    private bool _wasChatWindowActive;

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
        _uiLayer = new DialogueUILayer();
    }

    public override void UpdateUI(GameTime gameTime)
    {
        if (!Runtime.DialogueAPI.IsActive || _uiLayer == null)
            return;

        try
        {
            _uiLayer.Activate();
        }
        catch { }

        // “下次与希娅对话还会再问”取名弹窗：打开时暂停对话 UI 的推进，避免背后打字机继续跑。
        if (!PlayerNamePromptOverlay.IsOpen)
            PlayerNamePromptOverlay.TryAutoOpenForSiayDialogueStart();

        if (!PlayerNamePromptOverlay.IsOpen)
            _uiLayer.Update(gameTime);

        PlayerNamePromptOverlay.Update(gameTime);
    }

    public override void PostUpdateNPCs()
    {
        bool isInGameChat = !string.IsNullOrEmpty(Main.npcChatText) && Main.LocalPlayer.sign == -1 && !Main.editChest;

        if (Runtime.DialogueAPI.IsActive && isInGameChat)
        {
            if (!_wasChatWindowActive)
            {
                PlayerNamePromptOverlay.ResetDialogueSession();
                _wasChatWindowActive = true;
            }

            // 距离检测
            if (Runtime.DialogueAPI.TargetNPC != null && Main.LocalPlayer != null)
            {
                float distance = Vector2.Distance(Runtime.DialogueAPI.TargetNPC.Center, Main.LocalPlayer.Center);
                if (distance > MaxChatDistance)
                {
                    Runtime.DialogueAPI.Close();
                    _uiLayer.Deactivate();
                    _wasActive = false;
                    _wasChatWindowActive = false;
                    return;
                }
            }

            // 同步 UI
            var paragraph = Runtime.DialogueAPI.CurrentParagraph;
            if (paragraph != null)
                _uiLayer.SetDialogue(paragraph, Runtime.DialogueAPI.CurrentLanguage);

            // 弹窗打开时：阻断对话输入，避免“点弹窗=点到对话选项/继续”
            if (PlayerNamePromptOverlay.IsOpen)
            {
                _wasActive = true;
                return;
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
            _wasChatWindowActive = false;
        }
        else if (!isInGameChat && Runtime.DialogueAPI.IsActive)
        {
            // 游戏关闭了对话
            Runtime.DialogueAPI.Close();
            _uiLayer.Deactivate();
            _wasActive = false;
            _wasChatWindowActive = false;
        }
    }

    private void On_Main_GUIChatDraw(On_Main.orig_GUIChatDraw orig, Main self)
    {
        if (Runtime.DialogueAPI.IsActive && Runtime.DialogueAPI.TargetNPC != null)
        {
            _uiLayer.Draw(Main.spriteBatch);

            // 防止前一个 UI 留下 scissor 裁剪导致弹窗“其实画了但被裁没了”
            try
            {
                Main.spriteBatch.GraphicsDevice.ScissorRectangle = Main.spriteBatch.GraphicsDevice.Viewport.Bounds;
            }
            catch { }

            PlayerNamePromptOverlay.Draw(Main.spriteBatch);
        }
        else
        {
            _uiLayer.Deactivate();
            orig(self);
        }
    }
}
