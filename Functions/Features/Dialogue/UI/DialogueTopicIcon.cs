using Luxcinder.Core.Renderer;
using Luxcinder.Functions.UI.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;

namespace Luxcinder.Functions.Features.Dialogue.UI;

/// <summary>
/// 对话选项左侧“话题指示”图标：
/// - 固定使用贴图原始尺寸（避免被压扁/拉伸）
/// - 使用 PointClamp 保持像素清晰
/// </summary>
internal sealed class DialogueTopicIcon : LuxUIImage
{
    private readonly Asset<Texture2D> _notSelected;
    private readonly Asset<Texture2D> _selected;

    /// <summary>
    /// 选中态插值（0=未选中，1=选中）
    /// </summary>
    public float SelectedLerp { get; set; }

    public DialogueTopicIcon(Asset<Texture2D> notSelected, Asset<Texture2D> selected) : base(notSelected)
    {
        _notSelected = notSelected;
        _selected = selected;

        AllowResizingDimensions = true;
        ScaleToFit = false;
        ImageScale = 1f;
        Rotation = 0f;
        NormalizedOrigin = Vector2.Zero;
        RemoveFloatingPointsFromDrawPosition = true;
        SamplerStateOverride = SamplerState.PointClamp;
    }

    public void SetSelected(bool selected)
    {
        SelectedLerp = selected ? 1f : 0f;
    }

    protected override void DrawSelf(SpriteBatchX spriteBatch)
    {
        if (_notSelected == null || !_notSelected.IsLoaded)
            return;

        var notSelectedTex = _notSelected.Value;
        var selectedTex = _selected != null && _selected.IsLoaded ? _selected.Value : null;

        float t = MathHelper.Clamp(SelectedLerp, 0f, 1f);

        var dimensions = GetDimensions();
        var position = dimensions.Position() + new Vector2(dimensions.Width, dimensions.Height) * NormalizedOrigin;
        if (RemoveFloatingPointsFromDrawPosition)
            position = position.Floor();

        var origin = notSelectedTex.Size() * NormalizedOrigin;
        float scale = ImageScale;

        bool pushed = false;
        if (SamplerStateOverride != null && !ReferenceEquals(spriteBatch.CurrentState.SamplerState, SamplerStateOverride))
        {
            spriteBatch.PushWithSamplerState(SamplerStateOverride);
            pushed = true;
        }

        try
        {
            var baseColor = Color;
            var c0 = baseColor * (1f - t);
            spriteBatch.Draw(notSelectedTex, position, null, c0, Rotation, origin, scale, SpriteEffects.None, 0f);

            if (selectedTex != null && t > 0.001f)
            {
                var c1 = baseColor * t;
                spriteBatch.Draw(selectedTex, position, null, c1, Rotation, origin, scale, SpriteEffects.None, 0f);
            }
        }
        finally
        {
            if (pushed)
                spriteBatch.Pop();
        }
    }
}
