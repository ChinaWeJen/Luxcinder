using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;

namespace Luxcinder.Content.Tiles.Building.StoryRuins;

public sealed class RuinsRestorationVisualSystem : ModSystem
{
    public override void PostUpdateWorld()
    {
        if (Main.dedServ || Main.gameMenu) return;
        foreach (RuinsSiteId id in RuinsBuildingShared.RestorationSites)
        {
            if (!RuinsRestorationWorldSystem.TryGetSite(id, out RuinsSiteState site) ||
                site.Phase != RuinsRestorationPhase.Restoring) continue;
            float glow = RuinsRewardBeamTimeline.Glow(site.Timer);
            if (glow <= 0) continue;
            Vector2 landing = RuinsBuildingShared.GetGroundImpactPosition(site.TopLeft, RuinsBuildingShared.GetInfo(id));
            Lighting.AddLight(landing, new Vector3(0.8f, 0.68f, 0.35f) * glow);
        }
    }

    public override void PostDrawTiles()
    {
        if (Main.dedServ || Main.gameMenu) return;
        RuinsCorruptionEffect.Draw();
        bool started = false;
        try
        {
            foreach (RuinsSiteId id in RuinsBuildingShared.RestorationSites)
            {
                if (!RuinsRestorationWorldSystem.TryGetSite(id, out RuinsSiteState site) ||
                    site.Phase != RuinsRestorationPhase.Restoring ||
                    RuinsRewardBeamTimeline.Glow(site.Timer) <= 0) continue;
                Vector2 landing = RuinsBuildingShared.GetGroundImpactPosition(site.TopLeft, RuinsBuildingShared.GetInfo(id));
                Vector2 screen = RuinsCoordinates.WorldToScreen(landing, Main.screenPosition);
                if (screen.X < -180 || screen.X > Main.screenWidth + 180 || screen.Y < -180) continue;
                if (!started)
                {
                    Main.spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.Additive,
                        SamplerState.PointClamp, DepthStencilState.None, RasterizerState.CullNone,
                        null, Main.GameViewMatrix.TransformationMatrix);
                    started = true;
                }
                DrawBeam(screen, site.Timer, (int)id);
            }
        }
        finally { if (started) Main.spriteBatch.End(); }
    }

    private static void PixelRect(float x, float y, float width, float height, Color color)
    {
        if (width <= 0 || height <= 0) return;
        Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value,
            new Rectangle((int)(x / 2) * 2, (int)(y / 2) * 2, Math.Max(2, (int)width), Math.Max(2, (int)height)), color);
    }

    private static void DrawBeam(Vector2 ground, int tick, int seed)
    {
        float fade = RuinsRewardBeamTimeline.Glow(tick);
        float descent = RuinsRewardBeamTimeline.Descent(tick);
        float top = -64;
        float tip = MathHelper.Lerp(top, ground.Y, descent * descent);
        float pulse = 0.9f + 0.1f * MathF.Sin(tick * 0.5f);
        Color gold = new Color(255, 216, 126);
        // Nested hard-edged columns produce a pixel beam instead of a smooth gradient.
        PixelRect(ground.X - 26, top, 52, tip - top, gold * (fade * 0.12f));
        PixelRect(ground.X - 14, top, 28, tip - top, gold * (fade * 0.4f));
        PixelRect(ground.X - 6, top, 12, tip - top, Color.White * (fade * pulse));
        PixelRect(ground.X - 2, top, 4, tip - top, Color.White * fade);
        for (int i = 0; i < 18; i++)
        {
            float phase = (tick * (3 + i % 3) + i * 83 + seed * 23) % Math.Max(1, ground.Y - top);
            float y = top + phase;
            if (y > tip) continue;
            float x = ground.X + (i % 2 == 0 ? -1 : 1) * (18 + i % 4 * 6);
            PixelRect(x, y, 4, 8 + i % 3 * 4, gold * (fade * 0.6f));
        }
        if (tick < RuinsRewardBeamTimeline.ImpactTick) return;
        float age = tick - RuinsRewardBeamTimeline.ImpactTick;
        float burst = Math.Max(0, 1 - age / 38);
        PixelRect(ground.X - 48, ground.Y - 4, 96, 8, gold * fade);
        PixelRect(ground.X - 24, ground.Y - 10, 48, 20, Color.White * (fade * 0.75f));
        PixelRect(ground.X - 12 - age * 2, ground.Y - 2, 24 + age * 4, 4, gold * (fade * burst));
        for (int i = 0; i < 14; i++)
        {
            float vx = (i - 6.5f) * 0.48f;
            float y = ground.Y - age * (1.6f + i % 4 * 0.55f) + age * age * 0.035f;
            PixelRect(ground.X + vx * age, y, 4, 4, Color.White * (fade * burst));
        }
    }
}
