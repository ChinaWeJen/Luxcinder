using System;
using Luxcinder.Assets.Register;
using Luxcinder.Common.Graphics.Vfx;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.AquariusMirus;

internal static class LaserFenceRenderer
{
    private static Asset<Effect> _effect;
    internal static void Unload() => _effect = null;
    internal static void DrawRay(SpriteBatch batch, Vector2 from, Vector2 to, float beam, float opacity, Vector2 screen)
    {
        Effect effect = LuxShader.AquariusPrismBeam
            ?? (_effect ??= ModContent.Request<Effect>("Luxcinder/Assets/Shaders/AquariusPrismBeam", AssetRequestMode.ImmediateLoad)).Value;
        Matrix view = Main.GameViewMatrix.TransformationMatrix;
        from = Vector2.Transform(from - screen, view); to = Vector2.Transform(to - screen, view);
        Matrix projection = Matrix.CreateOrthographicOffCenter(0, Main.screenWidth, Main.screenHeight, 0, 0, 1);
        if (!VfxMaterials.TryConfigureBeam(effect, new BeamMaterial(from, to, beam, .25f, opacity),
            projection, (float)Main.GameUpdateCount / 60f, Main.GameViewMatrix.Zoom.X)) return;
        batch.End();
        batch.Begin(SpriteSortMode.Immediate, BlendState.Additive, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone, effect, Matrix.Identity);
        try
        {
            int padding = (int)MathF.Ceiling(60 * Math.Max(.5f, Main.GameViewMatrix.Zoom.X));
            int x = (int)MathF.Floor(Math.Min(from.X, to.X)) - padding, y = (int)MathF.Floor(Math.Min(from.Y, to.Y)) - padding;
            int right = (int)MathF.Ceiling(Math.Max(from.X, to.X)) + padding, bottom = (int)MathF.Ceiling(Math.Max(from.Y, to.Y)) + padding;
            batch.Draw(TextureAssets.MagicPixel.Value, new Rectangle(x, y, right - x, bottom - y), Color.White);
        }
        finally
        {
            batch.End();
            batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
                DepthStencilState.None, Main.Rasterizer, null, view);
        }
    }
    internal static void Draw(SpriteBatch batch, AquariusMirus boss, Vector2 screen)
    {
        // Share the ritual material, including its brush tip, ribbons, filaments and anchor halos.
        Effect effect = LuxShader.AquariusPrismBeam
            ?? (_effect ??= ModContent.Request<Effect>("Luxcinder/Assets/Shaders/AquariusPrismBeam", AssetRequestMode.ImmediateLoad)).Value;
        Matrix view = Main.GameViewMatrix.TransformationMatrix;
        Matrix projection = Matrix.CreateOrthographicOffCenter(0, Main.screenWidth, Main.screenHeight, 0, 0, 1);
        float zoom = Main.GameViewMatrix.Zoom.X;
        float time = (float)Main.GameUpdateCount / 60f;
        Vector2 Screen(Vector2 world) => Vector2.Transform(world - screen, view);
        batch.End();
        batch.Begin(SpriteSortMode.Immediate, BlendState.Additive, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone, effect, Matrix.Identity);
        try
        {
            int tick = boss.FenceRoundTick;
            bool moving = tick < LaserFenceRules.MoveTicks(boss.FenceFast) || boss.FenceReturning;
            for (int slot = 0; slot < 4; slot++)
            {
                Vector2 node = Screen(boss.FenceNodePosition(slot));
                if (moving)
                    for (int trail = 1; trail <= 3; trail++)
                        Stroke(Screen(boss.FenceNodePosition(slot, -trail * 2)), node, .18f / trail, 0, 1);
                Stroke(node, node, 0, 0, moving ? .35f : .65f, true);
            }
            if (boss.FenceReturning) return;
            for (int edge = 0; edge < 6; edge++)
            {
                if (!boss.TryGetFenceEdge(edge, out Vector2 from, out Vector2 to)) continue;
                from = Screen(from); to = Screen(to);
                int age = LaserFenceRules.BeamAge(tick, edge, boss.FenceFast);
                if (age < 0)
                {
                    float charge = Math.Clamp((tick - LaserFenceRules.PreviewStart(edge, boss.FenceFast) + 1f) / LaserFenceRules.Warning, 0, 1);
                    Stroke(from, to, .12f, .15f, charge * .6f);
                    Stroke(from, from, 0, .3f * charge, charge, true);
                }
                else if (LaserFenceRules.BeamActive(tick, edge, boss.FenceFast))
                    Stroke(from, to, 1, .55f, 1);
                else
                {
                    int end = edge < 4 ? LaserFenceRules.CloseTick(boss.FenceFast)
                        : tick - age + LaserFenceRules.BeamTicks(boss.FenceFast);
                    float fade = Math.Clamp(1f - (tick - end) / 5f, 0, 1);
                    Stroke(from, to, fade * .25f, 0, fade);
                }
            }
        }
        finally
        {
            batch.End();
            batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
                DepthStencilState.None, Main.Rasterizer, null, view);
        }
        void Stroke(Vector2 from, Vector2 to, float beam, float orb, float opacity, bool anchor = false)
        {
            if (opacity <= 0 || !VfxMaterials.TryConfigureBeam(effect,
                new BeamMaterial(from, to, beam, orb, opacity, anchor), projection, time, zoom)) return;
            int padding = (int)MathF.Ceiling(60 * Math.Max(.5f, zoom));
            int x = (int)MathF.Floor(Math.Min(from.X, to.X)) - padding;
            int y = (int)MathF.Floor(Math.Min(from.Y, to.Y)) - padding;
            int right = (int)MathF.Ceiling(Math.Max(from.X, to.X)) + padding;
            int bottom = (int)MathF.Ceiling(Math.Max(from.Y, to.Y)) + padding;
            batch.Draw(TextureAssets.MagicPixel.Value, new Rectangle(x, y, right - x, bottom - y), Color.White);
        }
    }
}
