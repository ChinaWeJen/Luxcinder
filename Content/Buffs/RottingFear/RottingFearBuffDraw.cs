using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;

namespace Luxcinder.Content.Buffs;

public sealed class RottingFearBuffDraw : GlobalBuff
{
    private static readonly Dictionary<int, RowState> RowStates = new();
    private static readonly Dictionary<int, ScaledBuff> ScaledBuffs = new();
    private static int _lastFrame = -1;

    public override bool PreDraw(SpriteBatch spriteBatch, int type, int buffIndex, ref BuffDrawParams drawParams)
    {
        int frame = (int)Main.GameUpdateCount;
        if (frame != _lastFrame)
        {
            RowStates.Clear();
            ScaledBuffs.Clear();
            _lastFrame = frame;
        }

        int rowKey = drawParams.MouseRectangle.Y;
        RowState state = RowStates.TryGetValue(rowKey, out RowState existing) ? existing : RowState.Empty;
        float offset = state.Offset;
        if (state.HasValue && drawParams.Position.X <= state.LastX + 0.1f)
            offset = 0f;

        if (offset != 0f)
        {
            drawParams.Position.X += offset;
            drawParams.TextPosition.X += offset;
            drawParams.MouseRectangle = new Rectangle(
                drawParams.MouseRectangle.X + (int)offset,
                drawParams.MouseRectangle.Y,
                drawParams.MouseRectangle.Width,
                drawParams.MouseRectangle.Height);
        }

        float scale = GetScale(type);
        if (scale > 1f)
        {
            Rectangle source = drawParams.SourceRectangle;
            if (source.Width <= 0 || source.Height <= 0)
                source = drawParams.Texture.Bounds;

            ScaledBuffs[buffIndex] = new ScaledBuff(drawParams.Texture, drawParams.Position, source, drawParams.DrawColor, scale);
            drawParams.DrawColor = Color.Transparent;

            drawParams.MouseRectangle = new Rectangle(
                drawParams.MouseRectangle.X,
                drawParams.MouseRectangle.Y,
                (int)(source.Width * scale),
                (int)(source.Height * scale));

            float extra = source.Width * (scale - 1f);
            RowStates[rowKey] = new RowState(offset + extra, drawParams.Position.X + source.Width);
        }
        else
        {
            RowStates[rowKey] = new RowState(offset, drawParams.Position.X + drawParams.MouseRectangle.Width);
        }

        return true;
    }

    public override void PostDraw(SpriteBatch spriteBatch, int type, int buffIndex, BuffDrawParams drawParams)
    {
        if (!ScaledBuffs.TryGetValue(buffIndex, out ScaledBuff data))
            return;

        spriteBatch.Draw(
            data.Texture,
            data.Position,
            data.Source,
            data.Color,
            0f,
            Vector2.Zero,
            data.Scale,
            SpriteEffects.None,
            0f);
    }

    private static float GetScale(int buffType)
    {
        if (buffType == ModContent.BuffType<RottingFearMid>())
            return 1.5f;
        if (buffType == ModContent.BuffType<RottingFearHigh>())
            return 2f;
        return 1f;
    }

    private readonly struct ScaledBuff
    {
        public readonly Texture2D Texture;
        public readonly Vector2 Position;
        public readonly Rectangle Source;
        public readonly Color Color;
        public readonly float Scale;

        public ScaledBuff(Texture2D texture, Vector2 position, Rectangle source, Color color, float scale)
        {
            Texture = texture;
            Position = position;
            Source = source;
            Color = color;
            Scale = scale;
        }
    }

    private readonly struct RowState
    {
        public readonly float Offset;
        public readonly float LastX;
        public readonly bool HasValue;

        public RowState(float offset, float lastX)
        {
            Offset = offset;
            LastX = lastX;
            HasValue = true;
        }

        public static RowState Empty => default;
    }
}
