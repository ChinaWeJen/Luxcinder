using Luxcinder.Functions.UISystem;
using Luxcinder.Functions.UISystem.UICore;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace Luxcinder.Content.Items.Debug;

/// <summary>
/// 调试任务 UI 层（注册到 LuxUISystem）
/// </summary>
public sealed class TaskDebuggingLayer : LuxcinderUILayer
{
    public override string InterfaceLayerName => "Luxcinder.Debug.TaskDebugging";

    private readonly LuxUI _ui;
    private readonly TaskDebuggingUIState _state;

    public TaskDebuggingLayer()
    {
        _ui = new LuxUI();
        _state = new TaskDebuggingUIState();
        _ui.SetState(_state);
    }

    public override void OnActivate()
    {
        _state.OnActivate();
    }

    public override void Update(GameTime gameTime)
    {
        if (!IsActive)
            return;

        _ui.Update(gameTime);
    }

    public override void Draw(SpriteBatch spriteBatch)
    {
        if (!IsActive)
            return;

        _ui.Draw(spriteBatch, Main._drawInterfaceGameTime);
    }
}

