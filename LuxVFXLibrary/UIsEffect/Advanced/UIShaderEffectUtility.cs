using Luxcinder.Core.Renderer;
using Microsoft.Xna.Framework.Graphics;

namespace Luxcinder.VFXLibrary.UIsEffect.Advanced;

internal static class UIShaderEffectUtility
{
    public static bool IsUsable(SpriteBatchX spriteBatch, Effect effect)
        => spriteBatch != null
            && effect != null
            && !effect.IsDisposed
            && effect.GraphicsDevice == spriteBatch.GraphicsDevice;

    public static bool TryPush(SpriteBatchX spriteBatch, Effect effect, BlendState blendState = null)
    {
        if (!IsUsable(spriteBatch, effect))
            return false;

        SpriteBatchXState state = spriteBatch.CurrentState;
        spriteBatch.Push(
            SpriteSortMode.Immediate,
            blendState ?? state.BlendState,
            state.SamplerState,
            state.DepthStencilState,
            state.RasterizerState,
            effect,
            state.TransformMatrix,
            state.ScissorRectangle);
        return true;
    }
}
