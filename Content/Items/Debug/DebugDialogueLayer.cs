using Luxcinder.Functions.UISystem;
using Luxcinder.Functions.UISystem.UICore;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace Luxcinder.Content.Items.Debug;

/// <summary>
/// 调试对话 UI 层（注册到 LuxUISystem）
/// </summary>
public class DebugDialogueLayer : LuxcinderUILayer
{
    public override string InterfaceLayerName => "Luxcinder.Debug.DialogueScriptDebugger";

    private LuxUI _userInterface;
    private DebugDialogueUIState _uiState;

    public DebugDialogueLayer()
    {
        _userInterface = new LuxUI();
        _uiState = new DebugDialogueUIState();
        _userInterface.SetState(_uiState);
    }

    /// <summary>
    /// 设置目标 NPC
    /// </summary>
    public void SetNPC(NPC npc)
    {
        _uiState.SetNPC(npc);
    }

    public override void OnActivate()
    {
        _uiState.OnActivate();
    }

    public override void OnDeactivate()
    {
    }

    public override void Update(GameTime gameTime)
    {
        if (IsActive)
        {
            _userInterface.Update(gameTime);
        }
    }

    public override void Draw(SpriteBatch spriteBatch)
    {
        if (IsActive)
        {
            _userInterface.Draw(spriteBatch, Main._drawInterfaceGameTime);
        }
    }
}
