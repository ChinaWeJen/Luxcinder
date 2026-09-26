using Luxcinder.Configs;
using Luxcinder.Functions.UI.Core;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace Luxcinder.Functions.Features.Dialogue.UI;

public class DialogueUILayer
{
    private readonly LuxUI _ui;
    private readonly DialogueUIState _state;

    public DialogueUILayer()
    {
        _ui = new LuxUI { ScaleMode = LuxUIScaleMode.FixedPixels };
        _state = new DialogueUIState();
        _state.Initialize();
    }

    public bool IsTypingComplete => _state.IsTypingComplete;

    public bool IsFadingOut => _state.IsFadingOut;

    public bool IsFadeOutComplete => _state.IsFadeOutComplete;

    public int GetAndClearSelectedOption() => _state.GetAndClearSelectedOption();

    public void Activate()
    {
        if (_state.IsFadingOut)
            _ui.SetState(null);
        _ui.SetState(_state);
    }

    public void RequestFadeOut()
    {
        if (_ui.CurrentState == _state)
            _state.BeginFadeOut();
    }

    public void Deactivate()
    {
        _ui.SetState(null);
        _state.Reset();
        Main.LocalPlayer.mouseInterface = false;
    }

    public void SetDialogue(Core.DialogueParagraph paragraph, string language)
    {
        _state.SetDialogue(paragraph, language);
    }

    public void Update(GameTime gameTime)
    {
        _ui.FixedScale = LuxcinderClientConfig.Instance?.LuxUiScale ?? 1f;
        _ui.Update(gameTime);
    }

    public void Draw(SpriteBatch spriteBatch)
    {
        _ui.Draw(spriteBatch, Main._drawInterfaceGameTime);
    }
}
