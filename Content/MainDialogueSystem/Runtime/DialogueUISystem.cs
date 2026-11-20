using Luxcinder.Content.MainDialogueSystem.UI;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Content.MainDialogueSystem.Runtime;

internal class DialogueUISystem : ModSystem
{
    private DialogueUILayer _uiLayer;
    private bool _wasActive;

    private const float MaxChatDistance = 500f;

    public override bool IsLoadingEnabled(Mod mod) => !Main.dedServ;

    public override void Load()
    {
        On_Main.GUIChatDraw += On_Main_GUIChatDraw;
        Main.OnPostDraw += OnPostDraw;
    }

    public override void Unload()
    {
        On_Main.GUIChatDraw -= On_Main_GUIChatDraw;
        Main.OnPostDraw -= OnPostDraw;
    }

    public override void PostSetupContent()
    {
        _uiLayer = new DialogueUILayer();
    }

    public override void UpdateUI(GameTime gameTime)
    {
        if (_uiLayer == null)
            return;

        if (DialogueAPI.IsActive)
        {
            try
            {
                _uiLayer.Activate();
            }
            catch { }

            _uiLayer.Update(gameTime);
        }
        else if (_uiLayer.IsFadingOut)
        {
            _uiLayer.Update(gameTime);
            if (_uiLayer.IsFadeOutComplete)
                _uiLayer.Deactivate();
        }
    }

    public override void PostUpdateNPCs()
    {
        if (_uiLayer == null)
            return;

        bool isInGameChat = !string.IsNullOrEmpty(Main.npcChatText) && Main.LocalPlayer.sign == -1 && !Main.editChest;
        NPC target = DialogueAPI.TargetNPC;
        if (DialogueAPI.IsActive && (Main.LocalPlayer.dead ||
            target != null && (!target.active || Main.LocalPlayer.talkNPC != target.whoAmI)))
            isInGameChat = false;

        if (DialogueAPI.IsActive && isInGameChat)
        {

            if (DialogueAPI.TargetNPC != null && Main.LocalPlayer != null)
            {
                float distance = Vector2.Distance(DialogueAPI.TargetNPC.Center, Main.LocalPlayer.Center);
                if (distance > MaxChatDistance)
                {
                    DialogueAPI.Close();
                    _uiLayer.RequestFadeOut();
                    _wasActive = false;
                    return;
                }
            }

            var paragraph = DialogueAPI.CurrentParagraph;
            if (paragraph != null)
                _uiLayer.SetDialogue(paragraph, DialogueAPI.CurrentLanguage);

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
            _uiLayer.RequestFadeOut();
            _wasActive = false;
        }
        else if (!isInGameChat && DialogueAPI.IsActive)
        {

            DialogueAPI.Close();
            _uiLayer.RequestFadeOut();
            _wasActive = false;
        }
    }

    private void On_Main_GUIChatDraw(On_Main.orig_GUIChatDraw orig, Main self)
    {
        // Own the complete NPC chat presentation; the original renderer also handles its old buttons.
        if (DialogueAPI.IsActive)
        {
            _uiLayer?.Draw(Main.spriteBatch);
            return;
        }
        if (_uiLayer?.IsFadingOut == true)
            return;
        orig(self);
    }

    private void OnPostDraw(GameTime gameTime)
    {
        if (_uiLayer == null)
            return;

        if (!DialogueAPI.IsActive && _uiLayer.IsFadingOut)
        {
            Main.spriteBatch.Begin();
            try
            {
                _uiLayer.Draw(Main.spriteBatch);
            }
            finally
            {
                Main.spriteBatch.End();
            }
            if (_uiLayer.IsFadeOutComplete)
                _uiLayer.Deactivate();
        }
    }
}
