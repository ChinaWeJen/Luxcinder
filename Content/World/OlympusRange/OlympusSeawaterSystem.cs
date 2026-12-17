#nullable enable

using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MonoMod.Cil;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent.Liquid;
using Terraria.Graphics;
using Terraria.Graphics.Light;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.World.OlympusRange;

[Autoload(Side = ModSide.Client)]
internal sealed class OlympusSeawaterSystem : ModSystem
{
    private readonly record struct WaterQuad(Vector2 Position, Rectangle? Source, VertexColors Light);

    private readonly List<WaterQuad> _water = new();
    private Asset<Effect>? _effect;
    private Texture2D? _waterAtlas;
    private bool _drawHookInstalled;

    public override void Load()
    {
        _effect = Mod.Assets.Request<Effect>("Assets/Shaders/OlympusSeawater");
        IL_LiquidRenderer.DrawNormalLiquids += RouteWaterQuads;
        On_LiquidRenderer.DrawNormalLiquids += DrawSeawater;
        On_LightingEngine.GetColor += AttenuateSubmergedLight;
    }

    public override void Unload()
    {
        On_LightingEngine.GetColor -= AttenuateSubmergedLight;
        On_LiquidRenderer.DrawNormalLiquids -= DrawSeawater;
        IL_LiquidRenderer.DrawNormalLiquids -= RouteWaterQuads;
        _drawHookInstalled = false;
        _water.Clear();
        _waterAtlas = null;
        _effect = null;
    }

    internal static float NightAmount()
    {
        if (!Main.dayTime) return 1f;

        const double twilight = 5400;
        float morning = MathHelper.SmoothStep(1f, 0f, (float)(Main.time / twilight));
        float evening = MathHelper.SmoothStep(0f, 1f,
            (float)((Main.time - (Main.dayLength - twilight)) / twilight));
        return Math.Max(morning, evening);
    }

    private static float VisibilityRange(float night) => MathHelper.Lerp(90f, 13f, night);

    private Vector3 AttenuateSubmergedLight(On_LightingEngine.orig_GetColor orig, LightingEngine engine, int x, int y)
    {
        Vector3 light = orig(engine, x, y);
        if (y < OlympusCrossing.WaterY || !_drawHookInstalled || _effect is not { IsLoaded: true } || !OlympusCrossing.Active)
            return light;

        // Dim solid scenery and entities that sample the light map below the waterline.
        float night = NightAmount();
        float range = VisibilityRange(night);
        float depth = (y - OlympusCrossing.WaterY + .33f) * 16f;
        float transmission = range / (range + depth);
        return light * MathHelper.Lerp(MathHelper.Lerp(.024f, .010f, night), 1f,
            transmission * transmission * transmission);
    }

    private void RouteWaterQuads(ILContext il)
    {
        var cursor = new ILCursor(il);
        if (!cursor.TryGotoNext(i => i.MatchCallvirt<TileBatch>(nameof(TileBatch.Draw)) &&
            i.Operand is Mono.Cecil.MethodReference draw && draw.Parameters.Count == 7))
        {
            Mod.Logger.Warn("Could not locate the Olympus seawater draw hook.");
            return;
        }

        cursor.Remove();
        cursor.EmitDelegate<Action<TileBatch, Texture2D, Vector2, Rectangle?, VertexColors, Vector2, float, SpriteEffects>>(RouteQuad);
        _drawHookInstalled = true;
    }

    private void RouteQuad(TileBatch batch, Texture2D texture, Vector2 position, Rectangle? source,
        VertexColors light, Vector2 origin, float scale, SpriteEffects effects)
    {
        if (texture != _waterAtlas || origin != Vector2.Zero || scale != 1f || effects != SpriteEffects.None)
        {
            batch.Draw(texture, position, source, light, origin, scale, effects);
            return;
        }

        _water.Add(new WaterQuad(position, source, light));
    }

    private void DrawSeawater(On_LiquidRenderer.orig_DrawNormalLiquids orig, LiquidRenderer renderer,
        SpriteBatch spriteBatch, Vector2 drawOffset, int waterStyle, float globalAlpha, bool isBackground)
    {
        if (!_drawHookInstalled || _effect is not { IsLoaded: true } effectAsset || !OlympusCrossing.Active)
        {
            orig(renderer, spriteBatch, drawOffset, waterStyle, globalAlpha, isBackground);
            return;
        }

        Texture2D atlas = renderer._liquidTextures[waterStyle].Value;
        _waterAtlas = atlas;
        try
        {
            orig(renderer, spriteBatch, drawOffset, waterStyle, globalAlpha, isBackground);
            _waterAtlas = null;
            if (_water.Count == 0) return;

            TileBatch batch = Main.tileBatch;
            Effect effect = effectAsset.Value;
            Viewport viewport = effect.GraphicsDevice.Viewport;
            effect.Parameters["MatrixTransform"].SetValue(
                Matrix.CreateOrthographicOffCenter(0, viewport.Width, viewport.Height, 0, 0, 1));
            effect.Parameters["uSea"].SetValue(new Vector4(-drawOffset.X, -drawOffset.Y,
                OlympusCrossing.WaterY * 16f, OlympusCrossing.SeaWidth * 16f));
            // Integral cycles over GlobalTimeWrappedHourly keep the wrap phase-continuous.
            effect.Parameters["uPhases"].SetValue(new Vector4(593f, 857f, 1399f, 263f)
                * (Main.GlobalTimeWrappedHourly * MathHelper.TwoPi / 3600f));
            effect.Parameters["uBackground"].SetValue(isBackground ? 1f : 0f);
            float night = NightAmount();
            effect.Parameters["uVisibility"].SetValue(new Vector3(night, VisibilityRange(night),
                isBackground ? 1f : LiquidRenderer.DEFAULT_OPACITY[LiquidID.Water]));
            float dawn = Main.dayTime
                ? MathHelper.SmoothStep(1f, 0f, (float)(Main.time / 9600d))
                : 0f;
            float dusk = Main.dayTime
                ? MathHelper.SmoothStep(0f, 1f,
                    (float)((Main.time - (Main.dayLength - 9600d)) / 9600d))
                : 0f;
            float solarHeight = Main.dayTime
                ? MathHelper.SmoothStep(-0.12f, 0.82f,
                    MathF.Sin((float)(Main.time / Main.dayLength * Math.PI)))
                : -0.18f;
            effect.Parameters["uAtmosphere"].SetValue(new Vector4(dusk, dawn, solarHeight,
                MathHelper.Clamp((0.46f - solarHeight) / 0.58f, 0f, 1f)));

            batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
                DepthStencilState.None, RasterizerState.CullCounterClockwise);
            // TileBatch applies the default sprite state in Begin; the custom pass must follow it.
            effect.CurrentTechnique.Passes[0].Apply();
            foreach (WaterQuad quad in _water)
                batch.Draw(atlas, quad.Position, quad.Source, quad.Light, Vector2.Zero, 1.0f, SpriteEffects.None);
            batch.End();
        }
        finally
        {
            _waterAtlas = null;
            _water.Clear();
        }
    }
}
