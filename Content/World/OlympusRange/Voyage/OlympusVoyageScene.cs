using Luxcinder.Assets.Register;
using Luxcinder.Content.Vehicles.Boats;
using Luxcinder.Content.World;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Luxcinder.Content.World.OlympusRange;

internal static class OlympusVoyageScene
{
    internal readonly record struct PassageView(Vector2 Deck, float Zoom, float Roll, Color Sky, Color Water,
        float Night, float SeaOffset, float Speed);

    internal static void PrepareTextures() => _ = OlympusOceanBackground.Texture;

    internal static void Draw(SpriteBatch batch, Texture2D pixel, Rectangle screen, float time,
        bool westbound, float horizon, float opacity, float boatAnchor, SubworldStarflightSystem avatar, PassageView? passage = null)
    {
        if (screen.IsEmpty || opacity <= 0f)
            return;

        float scale = Math.Min(screen.Width / 1600f, screen.Height / 720f);
        int surfaceY = (int)MathF.Round(horizon * screen.Height);
        float boatX = passage?.Deck.X ?? boatAnchor * screen.Width;

        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
            DepthStencilState.None, RasterizerState.CullNone);
        try
        {
            DrawOceanBackground(batch, pixel, screen, surfaceY, opacity, passage);
        }
        finally
        {
            batch.End();
        }

        if (LuxShader.BoatWaterWake is Effect effect)
            BoatWaterWake.DrawTransit(batch, effect, ProceduralNoises.WavyBlotchNoise, ProceduralNoises.DendriticNoise,
                new Vector2(boatX, surfaceY), westbound ? -1 : 1, time, opacity, passage?.Speed);

        Matrix view = Matrix.Identity;
        if (passage is PassageView pose)
            view = Matrix.CreateTranslation(-pose.Deck.X, -pose.Deck.Y, 0f) * Matrix.CreateScale(pose.Zoom, pose.Zoom, 1f) *
                Matrix.CreateTranslation(pose.Deck.X, pose.Deck.Y, 0f);
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
            DepthStencilState.None, RasterizerState.CullNone, null, view);
        try { DrawBoat(batch, pixel, boatX, surfaceY, time, westbound, opacity, avatar, scale, passage); }
        finally { batch.End(); }
    }

    private static void DrawOceanBackground(SpriteBatch batch, Texture2D pixel, Rectangle screen,
        int surfaceY, float opacity, PassageView? passage)
    {
        Texture2D ocean = OlympusOceanBackground.Texture;
        int oceanTop = surfaceY - OlympusOceanBackground.Waterline;
        int oceanBottom = oceanTop + ocean.Height;
        Color tint = (passage?.Water ?? Color.White) * opacity;
        Color sky = passage?.Sky ?? new Color(111, 176, 250);

        // The vanilla layer has a transparent sky and a flat color below its waves.
        batch.Draw(pixel, new Rectangle(0, 0, screen.Width, oceanTop + OlympusOceanBackground.OpaqueWaterRow),
            new Rectangle(0, 0, 1, 1), sky * opacity);
        if (oceanBottom < screen.Height)
            batch.Draw(ocean, new Rectangle(0, oceanBottom, screen.Width, screen.Height - oceanBottom),
                new Rectangle(0, ocean.Height - 1, 1, 1), tint);

        int scroll = passage is PassageView pose ? -(int)(pose.SeaOffset % ocean.Width) : (screen.Width - ocean.Width) / 2;
        OlympusOceanBackground.DrawTiles(batch, ocean, screen.Width, scroll,
            oceanTop, null, tint);
    }

    private static void DrawBoat(SpriteBatch batch, Texture2D pixel,
        float centerX, float surfaceY, float time, bool westbound, float opacity,
        SubworldStarflightSystem avatar, float scale, PassageView? passage)
    {
        float bob = (MathF.Sin(time * 2.15f) * 2.2f + MathF.Sin(time * 3.7f) * .6f) * scale;
        float deckY = passage?.Deck.Y ?? (surfaceY - BoatMount.DeckHeightAboveWater + bob);
        float night = passage?.Night ?? 0f;
        Color tint = OlympusDarkSeaLighting.NightTint(night) * opacity;
        BoatMount.Instance.DrawHull(batch, new Vector2(centerX, deckY).Floor(), tint,
            roll: passage?.Roll ?? 0f, direction: westbound ? -1 : 1, lanternIntensity: OlympusSeaSurfaceLighting.NightIntensity(night));

        Vector2 avatarPosition = new(centerX - 20f, deckY - 51f);
        SpriteEffects facing = westbound ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
        if (!avatar.DrawAvatar(batch, avatarPosition, tint, facing))
            DrawFallbackTraveler(batch, pixel, centerX, deckY, tint, scale, scale);
    }

    private static void DrawFallbackTraveler(SpriteBatch batch, Texture2D pixel,
        float centerX, float deckY, Color tint, float scaleX, float scaleY)
    {
        DrawRect(batch, pixel, centerX - 7f * scaleX, deckY - 37f * scaleY,
            14f * scaleX, 12f * scaleY, new Color(75, 48, 38).MultiplyRGBA(tint));
        DrawRect(batch, pixel, centerX - 6f * scaleX, deckY - 26f * scaleY,
            12f * scaleX, 12f * scaleY, new Color(224, 174, 126).MultiplyRGBA(tint));
        DrawRect(batch, pixel, centerX - 10f * scaleX, deckY - 15f * scaleY,
            20f * scaleX, 20f * scaleY, new Color(52, 126, 133).MultiplyRGBA(tint));
        DrawRect(batch, pixel, centerX - 8f * scaleX, deckY + 4f * scaleY,
            7f * scaleX, 11f * scaleY, new Color(54, 68, 87).MultiplyRGBA(tint));
        DrawRect(batch, pixel, centerX + 1f * scaleX, deckY + 4f * scaleY,
            7f * scaleX, 11f * scaleY, new Color(54, 68, 87).MultiplyRGBA(tint));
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
