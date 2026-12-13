using Luxcinder.Functions.UI.Runtime;
using Luxcinder.Common.Systems;
using Luxcinder.Functions.UI.Core;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace Luxcinder.Content.Items.Debug;

/// <summary>
/// 调试任务 UI 层（注册到 LuxUIManagerSystem）
/// </summary>
public sealed class TaskDebuggingLayer : LuxUILayer
{
    public override string InterfaceLayerName => "Luxcinder.Debug.TaskDebugging";

    private readonly LuxUI _ui;
    private TaskDebuggingUIState _state;
    private string _culture = LuxcinderLanguageSystem.CultureName;

    public TaskDebuggingLayer()
    {
        _ui = new LuxUI();
        _state = new TaskDebuggingUIState();
        _ui.SetState(_state);
    }

    public override void OnActivate()
    {
        string culture = LuxcinderLanguageSystem.CultureName;
        if (_culture != culture)
        {
            _culture = culture;
            _state = new TaskDebuggingUIState();
            _ui.SetState(_state);
        }
        else
        {
            _state.OnActivate();
        }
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

