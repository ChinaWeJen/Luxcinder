using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using ReLogic.Content;

namespace Luxcinder.Content.NPCs.Bosses.AquariusMirus;

internal static class TridentShaderRenderer
{
    private static Asset<Effect> _effect;
    internal static void Unload() => _effect = null;
    private static Effect Begin(SpriteBatch batch)
    {
        Effect effect = (_effect ??= ModContent.Request<Effect>("Luxcinder/Assets/Shaders/GloomSeaTrident", AssetRequestMode.ImmediateLoad)).Value;
        batch.End();
        effect.Parameters["MatrixTransform"].SetValue(Main.GameViewMatrix.TransformationMatrix
            * Matrix.CreateOrthographicOffCenter(0, Main.screenWidth, Main.screenHeight, 0, 0, 1));
        effect.Parameters["uTime"].SetValue((float)Main.GameUpdateCount / 60f);
        batch.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone, effect);
        return effect;
    }
    private static void End(SpriteBatch batch)
    {
        batch.End();
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
            DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);
    }
    private static void Quad(SpriteBatch batch, Effect effect, Vector2 center, Vector2 size, float rotation, float mode, float power, Texture2D texture = null)
    {
        if (power <= 0 || size.X <= 0 || size.Y <= 0) return;
        texture ??= TextureAssets.MagicPixel.Value;
        effect.Parameters["uCenter"].SetValue(center);
        effect.Parameters["uSize"].SetValue(size);
        effect.Parameters["uAxis"].SetValue(new Vector2(MathF.Cos(rotation), MathF.Sin(rotation)));
        effect.Parameters["uMode"].SetValue(mode);
        effect.Parameters["uPower"].SetValue(power);
        Rectangle source = mode == 2f ? texture.Bounds : new Rectangle(0, 0, 1, 1);
        batch.Draw(texture, center, source, Color.White, rotation, source.Size() * .5f,
            size / source.Size(), SpriteEffects.None, 0f);
    }
    private static void Line(SpriteBatch batch, Effect effect, Vector2 from, Vector2 to, float power, float width = 20f)
    {
        Vector2 delta = to - from;
        Quad(batch, effect, (from + to) * .5f, new Vector2(delta.Length(), width), delta.ToRotation(), 0f, power);
    }
    internal static void DrawNpc(SpriteBatch batch, NPC npc, TridentState state, float clock, Vector2 aim, Vector2 slamTarget,
        Vector2 attackStart, Vector2 attackTarget, Vector2 attackHome, float side, Vector2 screen)
    {
        if (state is not (TridentState.Charging or TridentState.Dashing or TridentState.Sweeping or TridentState.TideReturn or TridentState.TripleCast)) return;
        Effect effect = Begin(batch);
        try
        {
            if (state == TridentState.Charging)
                Line(batch, effect, npc.Center + aim * 144f - screen, npc.Center + aim * 1000f - screen,
                    Math.Clamp(clock / 54f, 0f, 1f) * .7f, 16f);
            if (state == TridentState.Dashing)
                Line(batch, effect, npc.Center - aim * 230f - screen, npc.Center - screen, .45f, 45f);
            if (state == TridentState.TripleCast)
            {
                Vector2 direction = (attackTarget - npc.Center).SafeNormalize(Vector2.UnitY);
                Line(batch, effect, npc.Center + direction * 144f - screen, npc.Center + direction * 1000f - screen, .65f, 16f);
            }
            if (state == TridentState.Sweeping && clock < GloomSeaTridentTimeline.SlamImpactTick)
                Quad(batch, effect, slamTarget - screen, new Vector2(165f, 40f), 0f, 3f, .8f);
            if (state == TridentState.TideReturn)
            {
                if (clock < TridentAttackRules.TideWarn)
                    Line(batch, effect, attackStart - screen, TridentAttackRules.TidePosition(TridentAttackRules.TideOutEnd,
                        attackStart, attackTarget, attackHome, side) - screen, .65f);
                else if (clock >= TridentAttackRules.TideOutEnd && clock < TridentAttackRules.TideReturnStart)
                {
                    Vector2 previous = npc.Center;
                    for (int i = 1; i <= 24; i++)
                    {
                        Vector2 next = TridentAttackRules.TidePosition(TridentAttackRules.TideReturnStart + i * 2f,
                            attackStart, attackTarget, attackHome, side);
                        Line(batch, effect, previous - screen, next - screen, .5f, 16f);
                        previous = next;
                    }
                }
                else
                {
                    Vector2 delta = TridentAttackRules.TidePosition(Math.Max(48, clock - 5), attackStart, attackTarget, attackHome, side) - npc.Center;
                    Quad(batch, effect, npc.Center + delta * .5f - screen, new Vector2(Math.Max(50f, delta.Length()), 80f), delta.ToRotation(), 4f, .65f);
                }
            }
        }
        finally { End(batch); }
    }
    internal static void DrawHazard(Projectile projectile, bool wave, int age)
    {
        SpriteBatch batch = Main.spriteBatch;
        Effect effect = Begin(batch);
        try
        {
            Vector2 center = projectile.Center - Main.screenPosition;
            float release = projectile.ai[2];
            if (wave)
            {
                if (age < release)
                    Quad(batch, effect, center + new Vector2(0f, 23f), new Vector2(64, 12), 0, 0, .6f);
                else
                {
                    float power = Math.Clamp((age - release + 1f) / 5f, 0, 1) * Math.Clamp((release + 30 - age) / 6f, 0, 1);
                    Quad(batch, effect, center, new Vector2(60, 52), 0, 1, power);
                }
            }
            else
            {
                Vector2 direction = projectile.velocity.SafeNormalize(Vector2.UnitY);
                if (age < release) Line(batch, effect, center, center + direction * 900f, .55f);
                Texture2D texture = TextureAssets.Npc[ModContent.NPCType<GloomSeaTrident>()].Value;
                Quad(batch, effect, center, new Vector2(70, 246), projectile.rotation, 2, age < release ? .4f : .9f, texture);
            }
        }
        finally { End(batch); }
    }
    internal static void DrawPhase(SpriteBatch batch, NPC boss, Vector2 ruin, float width, int tick, Vector2 screen)
    {
        float opacity = AquariusPhaseTimeline.FlameOpacity(tick);
        float ringTime = tick - AquariusPhaseTimeline.FlameEnd;
        if (opacity <= 0f && (ringTime < 0 || ringTime >= 72)) return;
        Effect effect = Begin(batch);
        try
        {
            if (opacity > 0f)
            {
                Vector2 head = boss.Top - new Vector2(0, 10);
                Quad(batch, effect, (head + ruin) * .5f - screen, new Vector2(width, Math.Max(1, ruin.Y - head.Y)),
                    0, 5, opacity);
            }
            if (ringTime >= 0 && ringTime < 72)
            {
                float radius = width * .5f + ringTime * 7f;
                Quad(batch, effect, ruin - screen, new Vector2(radius * 2.4f, radius * .85f), 0, 6,
                    1f - AquariusPhaseTimeline.Smooth(ringTime / 72f));
            }
        }
        finally { End(batch); }
    }
}

public sealed class TridentShaderSystem : ModSystem
{
    public override bool IsLoadingEnabled(Mod mod) => !Main.dedServ;
    public override void OnModUnload() => TridentShaderRenderer.Unload();
}
