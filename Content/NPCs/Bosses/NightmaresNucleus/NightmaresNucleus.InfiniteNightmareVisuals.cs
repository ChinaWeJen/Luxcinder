using System;
using Luxcinder.Assets.Register;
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

    private int InfiniteNightmareVisualAge => InfiniteNightmareVisualDurationTicks - _finalTransitionVisualTicks;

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

        if (age == InfiniteNightmareSpawnTick)
            EmitInfiniteNightmareBurst(eyeCenter);

        // 爆发后持续把玩家往后推（直到雾气结束）
        if (age > InfiniteNightmareSpawnTick && age <= InfiniteNightmareVisualDurationTicks)
            PushPlayersAwayContinuous(eyeCenter);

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
        ScreenShakeSystem.ShakeAt(eyeCenter, 11f, 2200f);

        // 雾气爆发的演出：从这一帧才开始屏幕模糊 + 白闪 + 把玩家推后
        BossPresentationSystem.Flash(new Color(235, 210, 255), ticks: 5, startAlpha: 0.45f);
        // 模糊从爆发开始，持续到雾气结束（hold 包络：淡入 → 保持 → 末尾淡出）
        BossPresentationSystem.Blur(9f, InfiniteNightmareVisualDurationTicks - InfiniteNightmareSpawnTick, hold: true);
        PushPlayersAway(eyeCenter);

        for (int i = 0; i < 36; i++)
        {
            float angle = MathHelper.TwoPi * i / 36f + Main.rand.NextFloat(-0.08f, 0.08f);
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

    /// <summary>雾气爆发把玩家往外推（只推本机玩家，避免多人不同步）。</summary>
    private static void PushPlayersAway(Vector2 center)
    {
        const float radius = 1000f;
        const float maxPush = 17f;

        foreach (Player player in Main.ActivePlayers)
        {
            if (!player.active || player.dead)
                continue;
            if (Main.netMode == NetmodeID.MultiplayerClient && player.whoAmI != Main.myPlayer)
                continue;

            Vector2 delta = player.Center - center;
            float distance = delta.Length();
            if (distance >= radius || distance < 1f)
                continue;

            float factor = 1f - distance / radius;
            Vector2 dir = delta / distance;
            dir.Y -= 0.18f; // 轻微上抬，避免贴地卡住
            dir.SafeNormalize(Vector2.UnitY);
            player.velocity += dir * (maxPush * factor);
            player.fallStart = (int)(player.position.Y / 16f); // 不打断跳跃手感
        }
    }

    /// <summary>爆发后每帧持续往外推（有速度上限，避免把玩家甩飞）。</summary>
    private static void PushPlayersAwayContinuous(Vector2 center)
    {
        const float radius = 1100f;
        const float maxOutwardSpeed = 6.5f;
        const float acceleration = 0.32f;

        foreach (Player player in Main.ActivePlayers)
        {
            if (!player.active || player.dead)
                continue;
            if (Main.netMode == NetmodeID.MultiplayerClient && player.whoAmI != Main.myPlayer)
                continue;

            Vector2 delta = player.Center - center;
            float distance = delta.Length();
            if (distance >= radius || distance < 1f)
                continue;

            Vector2 dir = delta / distance;
            if (Vector2.Dot(player.velocity, dir) < maxOutwardSpeed)
                player.velocity += dir * acceleration;
        }
    }

    private void DrawInfiniteNightmareFog(SpriteBatch spriteBatch, bool foreground)
    {
        if (_finalTransitionVisualTicks <= 0 || Main.dedServ)
            return;

        int age = InfiniteNightmareVisualAge;
        Vector2 eyeCenter = GetInfiniteNightmareEyeCenter() - Main.screenPosition;
        float time = (float)Main.GlobalTimeWrappedHourly;

        if (TryDrawDreamFogShader(age, eyeCenter, time, foreground))
            return;

        Texture2D fogTexture = ModContent.Request<Texture2D>(NightmareFogTexturePath).Value;
        Texture2D coreTexture = ModContent.Request<Texture2D>(NightmareFogCoreTexturePath).Value;

        if (!foreground)
            DrawInfiniteNightmareFogBack(fogTexture, coreTexture, eyeCenter, age, time);
        else
            DrawInfiniteNightmareFogFront(fogTexture, coreTexture, eyeCenter, age, time);
    }

    private static Texture2D _dreamFogPixel;

    // 三层叠加参数：尺寸倍率 / 层透明度（边缘互相羽化，做柔和体积感）
    private static readonly float[] FogLayerScale = { 1.00f, 1.34f, 0.72f };
    private static readonly float[] FogLayerAlpha = { 0.58f, 0.26f, 0.22f };

    /// <summary>
    /// 「永夜之梦」雾爆的 shader 版（<c>NightmareDreamFog.fx</c>）：
    /// 旋转烟团 + 三条放射气流 + 爆开冲击环 + 核心闪光，全部程序化，不依赖 16 帧烟贴图。
    /// 返回 true 表示已走 shader 路径（贴图版仅作兜底）。
    /// </summary>
    private bool TryDrawDreamFogShader(int age, Vector2 screenCenter, float time, bool foreground)
    {
        Effect effect = LuxShader.NightmareDreamFog;
        Texture2D noise = LuxNoiseTextures.Soft;
        if (effect is null || effect.IsDisposed || noise is null || noise.IsDisposed)
            return false;

        if (_dreamFogPixel is null || _dreamFogPixel.IsDisposed)
        {
            _dreamFogPixel = new Texture2D(Main.instance.GraphicsDevice, 1, 1);
            _dreamFogPixel.SetData(new[] { Color.White });
        }

        const int spawnTick = InfiniteNightmareSpawnTick;
        bool bursting = age >= spawnTick;
        float charge = MathHelper.Clamp(age / (float)spawnTick, 0f, 1f);
        int burstAge = Math.Max(0, age - spawnTick);
        float burstProgress = bursting ? MathHelper.Clamp(burstAge / 34f, 0f, 1f) : 0f;
        float burst = bursting ? 1f - MathF.Pow(1f - burstProgress, 3f) : 0f;
        float progress = MathHelper.Clamp(age / (float)InfiniteNightmareVisualDurationTicks, 0f, 1f);

        float opacity;
        float size;
        if (!bursting)
        {
            opacity = 0.30f + charge * 0.44f;
            size = MathHelper.Lerp(780f, 580f, charge);
        }
        else
        {
            float fade = 1f - MathHelper.Clamp((burstAge - 30f) / 200f, 0f, 1f);
            opacity = fade;
            size = MathHelper.Lerp(640f, 1500f, burst);
        }

        if (foreground)
        {
            // 前层只负责核心闪光与环，别把整团雾糊在眼睛前面
            float flashFade = bursting
                ? 1f - MathHelper.Clamp(burstAge / 18f, 0f, 1f)
                : 0.35f + charge * 0.45f;
            opacity *= 0.50f * flashFade;
            size *= 0.62f;
        }

        if (opacity <= 0.003f)
            return true;

        Vector3 tintMain = new Color(64, 12, 104).ToVector3();
        Vector3 tintSecondary = new Color(212, 96, 255).ToVector3();
        Vector3 stream0 = new Vector3(GetInfiniteNightmareStreamDirection(0), 0f);
        Vector3 stream1 = new Vector3(GetInfiniteNightmareStreamDirection(1), 0f);
        Vector3 stream2 = new Vector3(GetInfiniteNightmareStreamDirection(2), 0f);

        Vector2 zoom = Main.GameViewMatrix.Zoom;
        Vector2 worldSize = new Vector2(size) * zoom;
        Matrix view = Main.GameViewMatrix.TransformationMatrix;
        Matrix projection = Matrix.CreateOrthographicOffCenter(
            0f,
            Main.instance.GraphicsDevice.Viewport.Width,
            Main.instance.GraphicsDevice.Viewport.Height,
            0f,
            0f,
            1f);

        SpriteBatch sb = Main.spriteBatch;
        sb.End();
        sb.Begin(SpriteSortMode.Immediate, BlendState.Additive, SamplerState.LinearWrap,
            DepthStencilState.None, Main.Rasterizer, null, view);

        bool configured = VfxMaterials.TryConfigureDreamFog(
            effect,
            new DreamFogMaterial(progress, charge, burst, opacity, worldSize, tintMain, tintSecondary,
                stream0, stream1, stream2),
            view * projection,
            time);

        if (configured)
        {
            effect.CurrentTechnique.Passes[0].Apply();
            Main.instance.GraphicsDevice.Textures[1] = noise;
            Main.instance.GraphicsDevice.SamplerStates[1] = SamplerState.LinearWrap;

            // 三层叠加（Infernum Gas 的 soft mask × multi-octave 思路）：
            // 同一套 shader 用不同尺寸/透明度画三层，边缘互相羽化 → 不再"一坨硬"
            for (int layer = 0; layer < FogLayerScale.Length; layer++)
            {
                Color layerColor = Color.White * FogLayerAlpha[layer];
                sb.Draw(_dreamFogPixel, screenCenter, null, layerColor, 0f, new Vector2(0.5f),
                    new Vector2(size) * FogLayerScale[layer], SpriteEffects.None, 0f);
            }
        }

        sb.End();
        sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
            DepthStencilState.None, Main.Rasterizer, null, view);
        return configured;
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
        float burstFade = 1f - MathHelper.Clamp((burstAge - 24f) / 200f, 0f, 1f);
        float easedBurst = 1f - MathF.Pow(1f - burstProgress, 3f);

        DrawFogCluster(fogTexture, center, new Vector2(MathHelper.Lerp(0.62f, 2.7f, easedBurst)),
            time * 0.58f, new Color(88, 12, 133, 0), burstFade * 0.58f, age, 5);
        DrawFogCluster(fogTexture, center, new Vector2(MathHelper.Lerp(0.4f, 1.85f, easedBurst)),
            -time * 0.77f + 0.23f, new Color(180, 38, 226, 0), burstFade * 0.52f, age + 7, 4);
        DrawCoreGlow(coreTexture, center, MathHelper.Lerp(0.25f, 1.1f, easedBurst),
            new Color(116, 22, 174, 0), burstFade * 0.34f);

        float streamGrowth = 1f - MathF.Pow(1f - MathHelper.Clamp(burstAge / 30f, 0f, 1f), 3f);
        float streamFade = 1f - MathHelper.Clamp((burstAge - 42f) / 150f, 0f, 1f);
        for (int i = 0; i < 3; i++)
        {
            Vector2 direction = GetInfiniteNightmareStreamDirection(i);
            float length = 360f * streamGrowth;
            Vector2 streamCenter = center + direction * length * 0.42f;
            Vector2 scale = new Vector2(Math.Max(0.08f, length / 128f), 0.58f + i * 0.04f);
            DrawFogCluster(fogTexture, streamCenter, scale,
                time * (0.68f + i * 0.09f) + i * 0.37f,
                i == 1 ? new Color(117, 20, 172, 0) : new Color(147, 30, 198, 0),
                streamFade * 0.52f, age + i * 4, 3, direction.ToRotation());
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
            new Color(245, 126, 255, 0), flashFade * 0.95f);
        DrawFogCluster(fogTexture, center, new Vector2(0.42f + Math.Min(burstAge, 26) * 0.018f),
            -time * 0.84f, new Color(178, 48, 232, 0), coreFade * 0.48f, age + 11, 3);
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
        if (opacity <= 0.001f)
            return;

        for (int i = 0; i < layers; i++)
        {
            int frameIndex = Math.Abs(frameSeed + i * 5) % 16;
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
