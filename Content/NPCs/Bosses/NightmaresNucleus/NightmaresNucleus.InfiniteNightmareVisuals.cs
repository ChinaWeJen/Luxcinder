using System;
using Luxcinder.Common.Graphics.Particles;
using Luxcinder.Common.Graphics.Vfx;
using Luxcinder.Content.Effects;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.NightmaresNucleus;

public partial class NightmaresNucleus
{
    private const string NightmareFogCoreTexturePath = "Luxcinder/Assets/Textures/Particles/Particle_FusableBall";
    private const string NightmareFogTexturePath = "Luxcinder/Assets/Textures/Particles/Particle_SmokeAlt";

    private int InfiniteNightmareVisualAge => InfiniteNightmareDurationTicks - _finalTransitionVisualTicks;

    private Vector2 GetInfiniteNightmareEyeCenter()
    {
        return NPC.Center
            + new Vector2(BossDrawOffsetX + PupilBaseOffsetX, BossDrawOffsetY + PupilBaseOffsetY + GetHeartbeatOffsetY())
            + PupilOffset;
    }

    private void UpdateInfiniteNightmareVisualEffects()
    {
        if (Main.netMode == NetmodeID.Server)
            return;

        int age = InfiniteNightmareVisualAge;
        Vector2 eyeCenter = GetInfiniteNightmareEyeCenter();
        if (age == InfiniteNightmareSpawnTick)
            EmitInfiniteNightmareBurst(eyeCenter);
        if (VfxSystem.Settings.Intensity <= 0f)
            return;

        if (age >= 54 && age < InfiniteNightmareSpawnTick && age % 3 == 0)
        {
            float angle = Main.rand.NextFloat(MathHelper.TwoPi);
            Vector2 radial = angle.ToRotationVector2();
            Vector2 position = eyeCenter + radial * Main.rand.NextFloat(90f, 170f);
            Color color = Color.Lerp(new Color(74, 18, 112), new Color(205, 62, 238), Main.rand.NextFloat());
            new SmokeParticle(
                position,
                -radial * Main.rand.NextFloat(2.6f, 4.8f),
                color,
                Main.rand.Next(28, 42),
                Main.rand.NextFloat(0.28f, 0.55f),
                0.75f,
                Main.rand.NextFloat(MathHelper.TwoPi),
                useAlt: true).SpawnToPriority();
        }

        if (age > InfiniteNightmareSpawnTick && age <= InfiniteNightmareSpawnTick + 34 && age % 2 == 0)
        {
            for (int i = 0; i < 3; i++)
            {
                Vector2 direction = GetInfiniteNightmareStreamDirection(i);
                Vector2 normal = direction.RotatedBy(MathHelper.PiOver2);
                Vector2 position = eyeCenter
                    + direction * Main.rand.NextFloat(45f, 290f)
                    + normal * Main.rand.NextFloat(-34f, 34f);
                new SmokeParticle(
                    position,
                    direction * Main.rand.NextFloat(2.2f, 4.2f),
                    new Color(143, 35, 190),
                    Main.rand.Next(30, 48),
                    Main.rand.NextFloat(0.32f, 0.62f),
                    0.72f,
                    Main.rand.NextFloat(MathHelper.TwoPi),
                    useAlt: true).SpawnToPriority();
            }
        }
    }

    private void EmitInfiniteNightmareBurst(Vector2 eyeCenter)
    {
        SoundEngine.PlaySound(NightmaresNucleusSounds.Roar with { Volume = 1.1f, Pitch = -0.18f }, eyeCenter);
        SoundEngine.PlaySound(SoundID.NPCDeath13 with { Volume = 0.85f, Pitch = -0.35f }, eyeCenter);
        if (VfxSystem.Settings.Intensity <= 0f)
            return;
        ScreenShakeSystem.ShakeAt(eyeCenter, 4.8f * VfxSystem.Settings.FlashGain, 1500f);

        int particleCount = VfxSystem.Settings.ReducedFlashes ? 14 : 24;
        for (int i = 0; i < particleCount; i++)
        {
            float angle = MathHelper.TwoPi * i / particleCount + Main.rand.NextFloat(-0.08f, 0.08f);
            Vector2 direction = angle.ToRotationVector2();
            Color color = Color.Lerp(new Color(76, 12, 118), new Color(224, 68, 255), Main.rand.NextFloat());
            new SmokeParticle(
                eyeCenter + direction * Main.rand.NextFloat(15f, 50f),
                direction * Main.rand.NextFloat(4.5f, 11f),
                color,
                Main.rand.Next(34, 58),
                Main.rand.NextFloat(0.4f, 0.9f),
                0.9f,
                Main.rand.NextFloat(MathHelper.TwoPi),
                useAlt: i % 2 == 0).SpawnToPriority();
        }
    }

    private void DrawInfiniteNightmareFog(SpriteBatch spriteBatch, bool foreground)
    {
        if (_finalTransitionVisualTicks <= 0 || Main.dedServ)
            return;

        int age = InfiniteNightmareVisualAge;
        Vector2 eyeCenter = GetInfiniteNightmareEyeCenter() - Main.screenPosition;
        Texture2D fogTexture = ModContent.Request<Texture2D>(NightmareFogTexturePath).Value;
        Texture2D coreTexture = ModContent.Request<Texture2D>(NightmareFogCoreTexturePath).Value;
        float time = (float)Main.GlobalTimeWrappedHourly;

        if (!foreground)
            DrawInfiniteNightmareFogBack(fogTexture, coreTexture, eyeCenter, age, time);
        else
            DrawInfiniteNightmareFogFront(fogTexture, coreTexture, eyeCenter, age, time);
    }

    private static void DrawInfiniteNightmareFogBack(
        Texture2D fogTexture,
        Texture2D coreTexture,
        Vector2 center,
        int age,
        float time)
    {
        float charge = MathHelper.Clamp(age / (float)InfiniteNightmareSpawnTick, 0f, 1f);
        float pulse = 0.94f + MathF.Sin(age * 0.19f) * 0.06f;

        if (age < InfiniteNightmareSpawnTick)
        {
            DrawFogCluster(fogTexture, center, new Vector2(MathHelper.Lerp(1.1f, 0.58f, charge)) * pulse,
                time * 0.45f, new Color(70, 12, 108, 0), 0.32f + charge * 0.38f, age, 4);
            DrawFogCluster(fogTexture, center, new Vector2(MathHelper.Lerp(0.8f, 0.38f, charge)),
                -time * 0.62f + 0.41f, new Color(181, 38, 220, 0), 0.20f + charge * 0.44f, age + 5, 3);
            return;
        }

        int burstAge = age - InfiniteNightmareSpawnTick;
        float burstProgress = MathHelper.Clamp(burstAge / 32f, 0f, 1f);
        float burstFade = 1f - MathHelper.Clamp((burstAge - 24f) / 70f, 0f, 1f);
        float easedBurst = 1f - MathF.Pow(1f - burstProgress, 3f);

        DrawFogCluster(fogTexture, center, new Vector2(MathHelper.Lerp(0.62f, 2.7f, easedBurst)),
            time * 0.58f, new Color(88, 12, 133, 0), burstFade * 0.58f, age, 5);
        DrawFogCluster(fogTexture, center, new Vector2(MathHelper.Lerp(0.4f, 1.85f, easedBurst)),
            -time * 0.77f + 0.23f, new Color(180, 38, 226, 0), burstFade * 0.52f, age + 7, 4);
        DrawCoreGlow(coreTexture, center, MathHelper.Lerp(0.25f, 1.1f, easedBurst),
            new Color(116, 22, 174, 0), burstFade * 0.34f);

        float streamGrowth = 1f - MathF.Pow(1f - MathHelper.Clamp(burstAge / 30f, 0f, 1f), 3f);
        float streamFade = 1f - MathHelper.Clamp((burstAge - 42f) / 46f, 0f, 1f);
        for (int i = 0; i < 3; i++)
        {
            Vector2 direction = GetInfiniteNightmareStreamDirection(i);
            float length = 265f * streamGrowth;
            Vector2 streamCenter = center + direction * length * 0.42f;
            Vector2 scale = new Vector2(Math.Max(0.08f, length / 128f), 0.58f + i * 0.04f);
            DrawFogCluster(fogTexture, streamCenter, scale,
                time * (0.68f + i * 0.09f) + i * 0.37f,
                i == 1 ? new Color(117, 20, 172, 0) : new Color(147, 30, 198, 0),
                streamFade * 0.31f, age + i * 4, 3, direction.ToRotation());
        }
    }

    private static void DrawInfiniteNightmareFogFront(
        Texture2D fogTexture,
        Texture2D coreTexture,
        Vector2 center,
        int age,
        float time)
    {
        float charge = MathHelper.Clamp(age / (float)InfiniteNightmareSpawnTick, 0f, 1f);
        if (age < InfiniteNightmareSpawnTick)
        {
            DrawCoreGlow(coreTexture, center, MathHelper.Lerp(0.42f, 0.16f, charge),
                new Color(230, 88, 255, 0), 0.22f + charge * 0.62f);
            return;
        }

        int burstAge = age - InfiniteNightmareSpawnTick;
        float flashFade = 1f - MathHelper.Clamp(burstAge / 18f, 0f, 1f);
        float coreFade = 1f - MathHelper.Clamp((burstAge - 28f) / 62f, 0f, 1f);
        DrawCoreGlow(coreTexture, center, 0.18f + burstAge * 0.011f,
            new Color(245, 126, 255, 0), flashFade * 0.55f);
        DrawFogCluster(fogTexture, center, new Vector2(0.42f + Math.Min(burstAge, 26) * 0.018f),
            -time * 0.62f, new Color(178, 48, 232, 0), coreFade * 0.25f, age + 11, 3);
    }

    private static void DrawFogCluster(
        Texture2D texture,
        Vector2 position,
        Vector2 scale,
        float rotation,
        Color color,
        float opacity,
        int frameSeed,
        int layers,
        float baseRotation = 0f)
    {
        opacity *= VfxSystem.Settings.Intensity * VfxSystem.Settings.FlashGain;
        if (opacity <= 0.001f)
            return;

        for (int i = 0; i < layers; i++)
        {
            int frameIndex = Math.Abs(frameSeed / 5 + i * 5) % 16;
            Rectangle frame = texture.Frame(4, 4, frameIndex % 4, frameIndex / 4);
            float layerScale = 1f + i * 0.16f;
            float layerRotation = baseRotation + rotation * (i % 2 == 0 ? 1f : -0.72f) + i * 1.41f;
            Vector2 offset = (i * 2.19f + frameSeed * 0.17f).ToRotationVector2() * (5f + i * 4f) * scale.Y;
            Main.EntitySpriteDraw(
                texture,
                position + offset,
                frame,
                color * (opacity / Math.Max(1, layers - 1)),
                layerRotation,
                frame.Size() * 0.5f,
                scale * layerScale,
                SpriteEffects.None,
                0f);
        }
    }

    private static void DrawCoreGlow(Texture2D texture, Vector2 position, float scale, Color color, float opacity)
    {
        opacity *= VfxSystem.Settings.Intensity * VfxSystem.Settings.FlashGain;
        if (opacity <= 0.001f)
            return;

        Main.EntitySpriteDraw(
            texture,
            position,
            null,
            color * opacity,
            0f,
            texture.Size() * 0.5f,
            scale,
            SpriteEffects.None,
            0f);
    }

    private static Vector2 GetInfiniteNightmareStreamDirection(int index)
    {
        return (MathHelper.ToRadians(-90f + index * 120f)).ToRotationVector2();
    }
}
