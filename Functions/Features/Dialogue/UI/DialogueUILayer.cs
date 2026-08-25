using Luxcinder.Functions.UI.Core;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace Luxcinder.Functions.Features.Dialogue.UI;

/// <summary>
/// 对话 UI 层管理器
/// </summary>
public class DialogueUILayer
{
    private readonly LuxUI _ui;
    private readonly DialogueUIState _state;

    public DialogueUILayer()
    {
        _ui = new LuxUI();
        _state = new DialogueUIState();
        _state.Initialize();
    }

    public bool IsTypingComplete => _state.IsTypingComplete;

    public int GetAndClearSelectedOption() => _state.GetAndClearSelectedOption();

    public void Activate()
    {
        _ui.SetState(_state);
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
        _ui.Update(gameTime);
    }

    public void Draw(SpriteBatch spriteBatch)
    {
        _ui.Draw(spriteBatch, Main._drawInterfaceGameTime);
    }
}
