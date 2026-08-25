using Luxcinder.Core.Renderer;
using Luxcinder.Functions.UI.Core;
using Luxcinder.Functions.UI.Assets;
using Microsoft.Xna.Framework.Graphics;
using Terraria.UI;

namespace Luxcinder.Functions.UI.Components;

/// <summary>
/// 复选框组件
/// </summary>
public class LuxUICheckBox : LuxUIContainer
{
    #region 属性

    /// <summary>
    /// 是否选中
    /// </summary>
    public bool Checked { get; private set; }

    /// <summary>
    /// 是否可交互
    /// </summary>
    public bool CanInteract { get; set; }

    #endregion

    /// <summary>
    /// 初始化复选框
    /// </summary>
    public LuxUICheckBox()
    {
        Checked = false;
    }

    #region 状态控制

    /// <summary>
    /// 设置选中状态
    /// </summary>
    public void SetChecked(bool value)
    {
        if (Checked != value)
        {
            Checked = value;
        }
    }

    /// <summary>
    /// 切换选中状态
    /// </summary>
    public void Toggle()
    {
        SetChecked(!Checked);
    }

    #endregion

    #region 绘制

    protected override void DrawSelf(SpriteBatchX spriteBatch)
    {
        var dim = GetDimensions();
        var checkBoxTexture = UITextureAssets.CheckBoxFrame.Value;
        var checkTexture = UITextureAssets.CheckMark.Value;

        // 绘制外框
        spriteBatch.Draw(checkBoxTexture, dim.Center(), null, Color.White,
            0f, checkBoxTexture.Size() * 0.5f, 1f, SpriteEffects.None, 0);

        // 绘制选中状态
        if (Checked)
        {
            spriteBatch.Draw(checkTexture, dim.Center(), null, Color.White,
                0f, checkTexture.Size() * 0.5f, 1f, SpriteEffects.None, 0);
        }
    }

    #endregion

    #region 交互

    public override void LeftClick(LuxUIMouseEvent evt)
    {
        base.LeftClick(evt);
        if (CanInteract)
        {
            Toggle();
        }
    }

    #endregion
}
