using Luxcinder.Assets.Register;
using Luxcinder.Content.Vehicles.Boats;
using Luxcinder.Content.World;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Luxcinder.Content.World.OlympusRange;

internal static class OlympusVoyageScene
{
    internal static void PrepareTextures() => _ = OlympusOceanBackground.Texture;

    internal static void Draw(SpriteBatch batch, Texture2D pixel, Rectangle screen, float time,
        bool westbound, float horizon, float opacity, float boatAnchor, SubworldStarflightSystem avatar)
    {
        if (screen.IsEmpty || opacity <= 0f)
            return;

        float scale = Math.Min(screen.Width / 1600f, screen.Height / 720f);
        int surfaceY = (int)MathF.Round(horizon * screen.Height);
        float boatX = boatAnchor * screen.Width;

        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
            DepthStencilState.None, RasterizerState.CullNone);
        try
        {
            DrawOceanBackground(batch, pixel, screen, surfaceY, opacity);
        }
        finally
        {
            batch.End();
        }

        if (LuxShader.BoatWaterWake is Effect effect)
            BoatWaterWake.DrawTransit(batch, effect, ProceduralNoises.WavyBlotchNoise, ProceduralNoises.DendriticNoise,
                new Vector2(boatX, surfaceY), westbound ? -1 : 1, time, opacity);

        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
            DepthStencilState.None, RasterizerState.CullNone);
        try { DrawBoat(batch, pixel, boatX, surfaceY, time, westbound, opacity, avatar, scale); }
        finally { batch.End(); }
    }

    private static void DrawOceanBackground(SpriteBatch batch, Texture2D pixel, Rectangle screen,
        int surfaceY, float opacity)
    {
        Texture2D ocean = OlympusOceanBackground.Texture;
        int oceanTop = surfaceY - OlympusOceanBackground.Waterline;
        int oceanBottom = oceanTop + ocean.Height;
        Color tint = Color.White * opacity;

        // The vanilla layer has a transparent sky and a flat color below its waves.
        batch.Draw(pixel, new Rectangle(0, 0, screen.Width, oceanTop + OlympusOceanBackground.OpaqueWaterRow),
            new Rectangle(0, 0, 1, 1), new Color(111, 176, 250) * opacity);
        if (oceanBottom < screen.Height)
            batch.Draw(ocean, new Rectangle(0, oceanBottom, screen.Width, screen.Height - oceanBottom),
                new Rectangle(0, ocean.Height - 1, 1, 1), tint);

        OlympusOceanBackground.DrawTiles(batch, ocean, screen.Width, (screen.Width - ocean.Width) / 2,
            oceanTop, null, tint);
    }

    private static void DrawBoat(SpriteBatch batch, Texture2D pixel,
        float centerX, float surfaceY, float time, bool westbound, float opacity,
        SubworldStarflightSystem avatar, float scale)
    {
        float bob = (MathF.Sin(time * 2.15f) * 2.2f + MathF.Sin(time * 3.7f) * .6f) * scale;
        float deckY = surfaceY - BoatMount.DeckHeightAboveWater + bob;
        BoatMount.Instance.DrawHull(batch, new Vector2(centerX, deckY).Floor(), Color.White * opacity,
            roll: 0f, direction: westbound ? -1 : 1);

        Vector2 avatarPosition = new(centerX - 20f, deckY - 51f);
        SpriteEffects facing = westbound ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
        if (!avatar.DrawAvatar(batch, avatarPosition, Color.White * opacity, facing))
            DrawFallbackTraveler(batch, pixel, centerX, deckY, opacity, scale, scale);
    }

    private static void DrawFallbackTraveler(SpriteBatch batch, Texture2D pixel,
        float centerX, float deckY, float opacity, float scaleX, float scaleY)
    {
        DrawRect(batch, pixel, centerX - 7f * scaleX, deckY - 37f * scaleY,
            14f * scaleX, 12f * scaleY, new Color(75, 48, 38) * opacity);
        DrawRect(batch, pixel, centerX - 6f * scaleX, deckY - 26f * scaleY,
            12f * scaleX, 12f * scaleY, new Color(224, 174, 126) * opacity);
        DrawRect(batch, pixel, centerX - 10f * scaleX, deckY - 15f * scaleY,
            20f * scaleX, 20f * scaleY, new Color(52, 126, 133) * opacity);
        DrawRect(batch, pixel, centerX - 8f * scaleX, deckY + 4f * scaleY,
            7f * scaleX, 11f * scaleY, new Color(54, 68, 87) * opacity);
        DrawRect(batch, pixel, centerX + 1f * scaleX, deckY + 4f * scaleY,
            7f * scaleX, 11f * scaleY, new Color(54, 68, 87) * opacity);
    }

    private static void DrawRect(SpriteBatch batch, Texture2D pixel,
        float x, float y, float width, float height, Color color)
    {
        Rectangle destination = new(
            (int)MathF.Round(x),
            (int)MathF.Round(y),
            Math.Max(1, (int)MathF.Round(width)),
            Math.Max(1, (int)MathF.Round(height)));
        batch.Draw(pixel, destination, new Rectangle(0, 0, 1, 1), color);
    }
}
