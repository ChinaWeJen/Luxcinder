using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.AquariusMirus;

internal static class AquariusSmokeRenderer
{
    private static Asset<Effect> _effect;
    internal static void Unload() => _effect = null;

    internal static void Draw(SpriteBatch batch, NPC boss, Vector2 ruin, float width, int tick, Vector2 screen)
    {
        if (tick < AquariusPhaseTimeline.Arrival || tick > AquariusPhaseTimeline.TridentLaunch + GloomSeaTridentTimeline.ImpactTick + 60) return;
        Effect effect = (_effect ??= ModContent.Request<Effect>("Luxcinder/Assets/Shaders/AquariusRuinSmoke", AssetRequestMode.ImmediateLoad)).Value;
        float time = (tick - AquariusPhaseTimeline.Arrival) / 60f;
        float emergence = tick - AquariusPhaseTimeline.TridentLaunch;
        float rupture = AquariusPhaseTimeline.Smooth((emergence - GloomSeaTridentTimeline.ImpactTick) / 34f);
        float gather = AquariusPhaseTimeline.Smooth((tick - AquariusPhaseTimeline.Arrival) / 18f)
            * (1f - AquariusPhaseTimeline.Smooth((tick - AquariusPhaseTimeline.EmissionEnd) / 12f));
        float groundPower = AquariusPhaseTimeline.RuinSmokeOpacity(tick);
        float pressure = AquariusPhaseTimeline.Smooth((tick - AquariusPhaseTimeline.SmokeEnd) / 42f);
        // The central head aperture, rather than a point floating above the sprite.
        Vector2 source = boss.Top + new Vector2(0f, 44f);
        batch.End();
        effect.Parameters["MatrixTransform"].SetValue(Main.GameViewMatrix.TransformationMatrix
            * Matrix.CreateOrthographicOffCenter(0, Main.screenWidth, Main.screenHeight, 0, 0, 1));
        effect.Parameters["uTime"].SetValue(time);
        effect.Parameters["uStage"].SetValue(new Vector4(AquariusPhaseTimeline.SmokeFront(tick),
            AquariusPhaseTimeline.SmokeTail(tick), rupture, gather));
        batch.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone, effect);
        try
        {
            // Lower layers are wide and translucent; the body is dense and independently advected.
            Quad(batch, effect, ruin - new Vector2(0, 45) - screen, new Vector2(width * 1.25f, 200), 1, groundPower * .58f, 0);
            if (tick < AquariusPhaseTimeline.SmokeEnd)
            {
                Vector2 center = (source + ruin) * .5f - screen;
                float height = Math.Max(1f, ruin.Y - source.Y);
                Quad(batch, effect, center, new Vector2(width * 1.12f, height), 0, .36f, 0);
                Quad(batch, effect, center, new Vector2(width * .9f, height), 0, .78f, 1);
                Quad(batch, effect, center, new Vector2(width, height), 0, .34f, 2);
                Quad(batch, effect, source - screen, new Vector2(85, 68), 3, .9f, 0);
            }
            float jam = 1f - .15f * AquariusPhaseTimeline.Smooth((emergence - GloomSeaTridentTimeline.RiseEnd) / 18f)
                * (1f - AquariusPhaseTimeline.Smooth((emergence - GloomSeaTridentTimeline.JamEnd) / 30f));
            float reveal = 1f - AquariusPhaseTimeline.Smooth(emergence / GloomSeaTridentTimeline.RiseEnd) * .45f;
            Quad(batch, effect, ruin - new Vector2(0, 8) - screen, new Vector2(width * jam, 120 + 35 * pressure),
                1, groundPower * reveal * .85f, 2);
            float waveTime = tick - AquariusPhaseTimeline.SmokeEnd;
            if (waveTime >= 0 && waveTime < 60)
                Quad(batch, effect, ruin - screen, new Vector2(width * (1 + waveTime / 60f), 90 + waveTime),
                    2, (1f - waveTime / 60f) * .7f, 1);
            if (rupture > 0 && rupture < 1)
                Quad(batch, effect, ruin - new Vector2(0, 25) - screen, new Vector2(width * (1 + rupture), 120 + rupture * 90),
                    2, (1f - rupture) * .85f, 3);
        }
        finally
        {
            batch.End();
            batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
                DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);
        }
    }

    private static void Quad(SpriteBatch batch, Effect effect, Vector2 center, Vector2 size, float mode, float power, float layer)
    {
        if (power <= 0) return;
        effect.Parameters["uCenter"].SetValue(center);
        effect.Parameters["uSize"].SetValue(size);
        effect.Parameters["uMode"].SetValue(mode);
        effect.Parameters["uPower"].SetValue(power);
        effect.Parameters["uLayer"].SetValue(layer);
        batch.Draw(TextureAssets.MagicPixel.Value, center, new Rectangle(0, 0, 1, 1), Color.White,
            0f, new Vector2(.5f), size, SpriteEffects.None, 0f);
    }
}
