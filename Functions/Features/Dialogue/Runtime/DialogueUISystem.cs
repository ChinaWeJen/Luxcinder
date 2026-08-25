using Luxcinder.Functions.Features.Dialogue.UI;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Functions.Features.Dialogue.Runtime;

/// <summary>
/// NPC 对话系统 2.0 核心 ModSystem
/// </summary>
internal class DialogueUISystem : ModSystem
{
    private DialogueUILayer _uiLayer;
    private bool _wasActive;

    // 距离检测
    private const float MaxChatDistance = 500f;

    public override bool IsLoadingEnabled(Mod mod) => !Main.dedServ;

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
        if (!DialogueAPI.IsActive || _uiLayer == null)
            return;

        try
        {
            _uiLayer.Activate();
        }
        catch { }

        _uiLayer.Update(gameTime);
    }

    public override void PostUpdateNPCs()
    {
        if (_uiLayer == null)
            return;

        bool isInGameChat = !string.IsNullOrEmpty(Main.npcChatText) && Main.LocalPlayer.sign == -1 && !Main.editChest;

        if (DialogueAPI.IsActive && isInGameChat)
        {
            // 距离检测
            if (DialogueAPI.TargetNPC != null && Main.LocalPlayer != null)
            {
                float distance = Vector2.Distance(DialogueAPI.TargetNPC.Center, Main.LocalPlayer.Center);
                if (distance > MaxChatDistance)
                {
                    DialogueAPI.Close();
                    _uiLayer.Deactivate();
                    _wasActive = false;
                    return;
                }
            }

            // 同步 UI
            var paragraph = DialogueAPI.CurrentParagraph;
            if (paragraph != null)
                _uiLayer.SetDialogue(paragraph, DialogueAPI.CurrentLanguage);

            // 处理用户输入
            int selectedOption = _uiLayer.GetAndClearSelectedOption();
            if (selectedOption != -1)
            {
                var options = DialogueAPI.GetAvailableOptions();
                if (options.Count > 0)
                {
                    if ((uint)selectedOption < (uint)options.Count)
                    {
                        string spoken = options[selectedOption]?.Text?.Get(DialogueAPI.CurrentLanguage) ?? "";
                        spoken = DialogueTextFormatter.FormatForDisplay(spoken);
                        PlayerOptionSpeechPopupSystem.Show(Main.LocalPlayer, spoken);
                    }
                    DialogueAPI.SelectOption(selectedOption);
                }
                else
                {
                    DialogueAPI.Continue();
                }
            }

            _wasActive = true;
        }
        else if (_wasActive && !DialogueAPI.IsActive)
        {
            // 对话结束
            _uiLayer.Deactivate();
            _wasActive = false;
        }
        else if (!isInGameChat && DialogueAPI.IsActive)
        {
            // 游戏关闭了对话
            DialogueAPI.Close();
            _uiLayer.Deactivate();
            _wasActive = false;
        }
    }

    private void On_Main_GUIChatDraw(On_Main.orig_GUIChatDraw orig, Main self)
    {
        if (_uiLayer != null && DialogueAPI.IsActive && DialogueAPI.TargetNPC != null)
        {
            _uiLayer.Draw(Main.spriteBatch);
        }
        else
        {
            _uiLayer.Deactivate();
            orig(self);
        }
    }
}
