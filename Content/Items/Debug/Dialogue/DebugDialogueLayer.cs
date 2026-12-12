using Luxcinder.Common.Systems;
using Luxcinder.Functions.UI.Core;
using Luxcinder.Functions.UI.Runtime;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace Luxcinder.Content.Items.Debug.Dialogue;

public sealed class DebugDialogueLayer : LuxUILayer
{
    private readonly LuxUI _userInterface;
    private DebugDialogueUIState _uiState;
    private string _culture = LuxcinderLanguageSystem.CultureName;

    public override string InterfaceLayerName => "Luxcinder.Debug.DialogueScriptDebugger";

    public DebugDialogueLayer()
    {
        _userInterface = new LuxUI();
        _uiState = new DebugDialogueUIState();
        _userInterface.SetState(_uiState);
    }

    public override void OnActivate()
    {
        string culture = LuxcinderLanguageSystem.CultureName;
        if (_culture != culture)
        {
            _culture = culture;
            _uiState = new DebugDialogueUIState();
            _userInterface.SetState(_uiState);
        }
        else
        {
            _uiState.OnActivate();
        }
    }

    public override void Update(GameTime gameTime)
    {
        if (IsActive)
            _userInterface.Update(gameTime);
    }

    public override void Draw(SpriteBatch spriteBatch)
    {
        if (IsActive)
            _userInterface.Draw(spriteBatch, Main._drawInterfaceGameTime);
    }
}
