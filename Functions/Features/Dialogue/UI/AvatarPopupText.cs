using System.Linq;
using Luxcinder.Core.Renderer;
using Luxcinder.Functions.UISystem.UICore;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terraria.GameContent;
using Terraria.UI.Chat;

namespace Luxcinder.Functions.NPCChat2.UI;

public sealed class AvatarPopupText : LuxUIContainer
{
    private const float TotalDurationSeconds = 1.8f;
    private const float FadeInSeconds = 0.14f;
    private const float FadeOutSeconds = 0.50f;
    private const float PopSeconds = 0.22f;
    private const float FloatUpPixels = 26f;
    private const float WigglePixels = 2.2f;
    private const float WiggleSpeed = 8.5f;

    private string _text;
    private float _age;

    public float MasterAlpha { get; set; } = 1f;
    public Color TextColor { get; private set; } = Color.White;
    public new bool IsActive => Visible && _age < TotalDurationSeconds && !string.IsNullOrEmpty(_text);

    public AvatarPopupText()
    {
        Visible = false;
        IgnoresMouseInteraction = true;
    }

    public void Trigger(string text, Color color)
    {
        _text = text ?? "";
        TextColor = color;
        _age = 0f;
        Visible = !string.IsNullOrEmpty(_text);
    }

    public void Clear()
    {
        _text = null;
        _age = 0f;
        Visible = false;
    }

    public override void Update(GameTime gameTime)
    {
        base.Update(gameTime);

        if (!Visible)
            return;

        _age += (float)gameTime.ElapsedGameTime.TotalSeconds;
        if (_age >= TotalDurationSeconds)
        {
            Clear();
        }
    }

    protected override void DrawSelf(SpriteBatchX spriteBatch)
    {
        if (!Visible || string.IsNullOrEmpty(_text))
            return;

        float t = MathHelper.Clamp(_age / TotalDurationSeconds, 0f, 1f);

        float fadeIn = FadeInSeconds <= 0f ? 1f : MathHelper.Clamp(_age / FadeInSeconds, 0f, 1f);
        float fadeOut = FadeOutSeconds <= 0f ? 1f : MathHelper.Clamp((TotalDurationSeconds - _age) / FadeOutSeconds, 0f, 1f);
        float alpha = SmootherStep01(Math.Min(fadeIn, fadeOut)) * MathHelper.Clamp(MasterAlpha, 0f, 1f);
        if (alpha <= 0.001f)
            return;

        float popT = PopSeconds <= 0f ? 1f : MathHelper.Clamp(_age / PopSeconds, 0f, 1f);
        float scale = MathHelper.Lerp(0.86f, 1.02f, EaseOutBack(popT));
        scale = MathHelper.Lerp(scale, 1.00f, SmootherStep01(MathHelper.Clamp((popT - 0.55f) / 0.45f, 0f, 1f)));

        float floatY = -MathHelper.Lerp(0f, FloatUpPixels, SmootherStep01(t));
        float wiggleX = (MathF.Sin(_age * WiggleSpeed) * WigglePixels) * (1f - t);

        DynamicSpriteFont font = FontAssets.MouseText.Value;
        Vector2 baseScale = new Vector2(scale);
        Vector2 textSize = ChatManager.GetStringSize(font, _text, Vector2.One) * scale;

        var dims = GetDimensions();
        Vector2 anchor = dims.Position();
        Vector2 position = anchor + new Vector2(wiggleX, floatY) - new Vector2(textSize.X / 2f, textSize.Y);

        Color curColor = TextColor * alpha;
        Color shadowColor = new(0, 0, 0, (byte)(curColor.A * 0.9f));

        spriteBatch.Push(SpriteSortMode.Deferred, BlendState.AlphaBlend);
        try
        {
            var snippets = ChatManager.ParseMessage(_text, curColor).ToArray();
            ChatManager.ConvertNormalSnippets(snippets);

            ChatManager.DrawColorCodedStringShadow(
                spriteBatch.WrappedSpriteBatch, font, snippets, position,
                shadowColor, 0f, Vector2.Zero, baseScale, -1f, 1.5f);
            ChatManager.DrawColorCodedString(
                spriteBatch.WrappedSpriteBatch, font, snippets, position,
                curColor, 0f, Vector2.Zero, baseScale, out var _, -1f);
        }
        finally
        {
            spriteBatch.Pop();
        }
    }

    private static float SmootherStep01(float x)
    {
        x = MathHelper.Clamp(x, 0f, 1f);
        return x * x * x * (x * (x * 6f - 15f) + 10f);
    }

    private static float EaseOutBack(float x)
    {
        x = MathHelper.Clamp(x, 0f, 1f);
        const float c1 = 1.70158f;
        const float c3 = c1 + 1f;
        float t = x - 1f;
        return 1f + c3 * t * t * t + c1 * t * t;
    }
}
