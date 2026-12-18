using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;
using Luxcinder.Assets.Register;
using Luxcinder.Content.Projectiles.Bosses.NightmaresNucleusProjectiles;

namespace Luxcinder.Common.Graphics;

/// <summary>
/// 360° 预警的象限**柱体**（自绘，不吃 shader）：用 <see cref="ProceduralNoises.SoftStripPremultiplied"/>
/// 沿径向拉成一根根柱子，横截面自带羽化，柱子之间留缝。
/// 以场地对角线为分界：真伤区重色、安全区轻色（同色相，只靠浓度区分）；
/// 基准图案真伤区在分界前、变种图案在分界后；分界与当前扫过前沿各拉一条亮线。
/// 画在 <c>PostDrawTiles</c>（世界之上），不会被星云背景 / 花丛雾盖掉。
/// </summary>
public static class WarningSectorFx
{
    /// <summary>每个象限切多少根柱子。</summary>
    private const int ColumnsPerQuadrant = 12;

    /// <summary>柱子的径向长度（世界像素）。</summary>
    private const float ColumnRadius = 1250f;

    /// <summary>柱子靠圆心这一端的起画半径，避免所有柱子在中心糊成一坨亮斑。</summary>
    private const float ColumnInnerRadius = 36f;

    /// <summary>柱体统一色相（与本 Boss 的激光同族）；重/轻只靠浓度区分，不换颜色。</summary>
    private static readonly Color SectorColor = new(255, 92, 255);

    /// <summary>象限切换 / 预警结束时的淡出速度（每 tick 减少的亮度，约 18 tick 淡完）。</summary>
    private const float SectorFadePerTick = 0.055f;

    private static SpriteBatch _batch;
    private static bool _loggedNoBeam;
    private static bool _loggedFound;
    private static bool _loggedNoTexture;
    private static bool _loggedDrawFailed;

    // 四个象限各自记住「扫到哪 / 还剩多少亮度」，让旧象限淡出而不是瞬间消失
    private static readonly float[] _sectorProgress = new float[4];
    private static readonly float[] _sectorFade = new float[4];
    /// <summary>当前 360° 预警每个象限的分界角（弧度，从象限起点顺时针到场地对角线）。</summary>
    private static readonly float[] _quadrantSplits =
    {
        MathHelper.PiOver4, MathHelper.PiOver4, MathHelper.PiOver4, MathHelper.PiOver4
    };
    /// <summary>true = 变种图案（真伤区在分界后）；false = 基准图案（真伤区在分界前）。</summary>
    private static bool _secondHalf;
    private static Vector2 _sectorCenter;
    private static uint _lastFadeTick;
    private static int _lastBeamIdentity = -1;

    /// <summary>由已注册的 ModSystem 在 PostDrawTiles 调用：找到当前预警光束并画柱体。</summary>
    public static void DrawActive()
    {
        if (Main.dedServ || Main.gameMenu)
            return;

        int beamType = ModContent.ProjectileType<NightmareLaserBeam>();
        bool found = false;

        // 每 tick 只衰减一次（PostDrawTiles 一帧可能来不止一次）
        uint tick = Main.GameUpdateCount;
        bool stepped = tick != _lastFadeTick;
        if (stepped)
        {
            _lastFadeTick = tick;
            for (int q = 0; q < _sectorFade.Length; q++)
                _sectorFade[q] = MathF.Max(0f, _sectorFade[q] - SectorFadePerTick);
        }

        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile projectile = Main.projectile[i];
            if (!projectile.active || projectile.type != beamType)
                continue;
            if (projectile.ModProjectile is not NightmareLaserBeam beam || !beam.PreviewTrail)
                continue;

            found = true;
            _secondHalf = beam.PreviewSecondHalf;
            for (int q = 0; q < _quadrantSplits.Length; q++)
                _quadrantSplits[q] = beam.PreviewSectorSplit(q);

            float start = projectile.ai[0];
            float rel = MathHelper.WrapAngle(projectile.rotation - start);
            if (rel < 0f)
                rel += MathHelper.TwoPi;

            int quadrant = (int)(rel / MathHelper.PiOver2);
            float local = rel - quadrant * MathHelper.PiOver2;
            float progress = MathHelper.Clamp(local / MathHelper.PiOver2, 0f, 1f);

            if (!_loggedFound)
            {
                _loggedFound = true;
                ModLoader.GetMod("Luxcinder")?.Logger.Info($"[WarningSector] columns q={quadrant} p={progress:0.00}");
            }

            // 当前象限维持满亮度，旧象限靠上面的衰减自然淡出
            if (projectile.identity != _lastBeamIdentity)
            {
                // 新一轮 360° 预警：清掉上一轮残留的进度/淡出
                _lastBeamIdentity = projectile.identity;
                Array.Clear(_sectorProgress);
                Array.Clear(_sectorFade);
            }

            _sectorCenter = projectile.Center;
            float previous = _sectorProgress[quadrant];
            _sectorProgress[quadrant] = progress >= previous - 0.02f
                ? MathF.Max(previous, progress)
                : progress;
            _sectorFade[quadrant] = 1f;
            break;
        }

        for (int q = 0; q < _sectorFade.Length; q++)
        {
            if (_sectorFade[q] > 0.01f && _sectorProgress[q] > 0.01f)
                DrawColumns(_sectorCenter, q, _sectorProgress[q], _sectorFade[q]);
        }

        if (!found && !_loggedNoBeam)
        {
            _loggedNoBeam = true;
            ModLoader.GetMod("Luxcinder")?.Logger.Info("[WarningSector] no preview beam active");
        }
    }

    private static void DrawColumns(Vector2 worldCenter, int quadrant, float progress, float opacity)
    {
        Texture2D strip = ProceduralNoises.SoftStripPremultiplied;
        if (strip is null || strip.IsDisposed)
        {
            if (!_loggedNoTexture)
            {
                _loggedNoTexture = true;
                ModLoader.GetMod("Luxcinder")?.Logger.Info("[WarningSector] SoftStripPremultiplied unavailable");
            }
            return;
        }

        float swept = MathHelper.Clamp(progress, 0f, 1f) * MathHelper.PiOver2;
        if (swept <= 0.01f)
            return;

        GraphicsDevice device = Main.instance.GraphicsDevice;
        if (_batch is null || _batch.IsDisposed || _batch.GraphicsDevice != device)
            _batch = new SpriteBatch(device);

        float time = Main.GlobalTimeWrappedHourly;
        Vector2 screenCenter = worldCenter - Main.screenPosition;
        float qStart = quadrant * MathHelper.PiOver2;
        float cell = MathHelper.PiOver2 / ColumnsPerQuadrant;

        // 柱子横截面宽度按柱长中段估算（越远弧长越大，视觉上柱子自然向外张开）
        float arcWidth = ColumnRadius * cell;
        Vector2 origin = new(0f, strip.Height * 0.5f);
        float barLength = ColumnRadius - ColumnInnerRadius;

        try
        {
            _batch.Begin(SpriteSortMode.Deferred, BlendState.Additive, SamplerState.LinearClamp,
                DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);

            for (int i = 0; i < ColumnsPerQuadrant; i++)
            {
                float localStart = i * cell;
                if (localStart >= swept)
                    break;

                float localCenter = localStart + cell * 0.5f;
                // 最后一根柱随扫过进度淡入
                float strength = MathHelper.Clamp((swept - localStart) / cell, 0f, 1f);
                float split = _quadrantSplits[quadrant];
                // 真伤区重色：基准图案在分界前，变种图案在分界后
                bool heavy = _secondHalf ? localCenter >= split : localCenter < split;

                float worldAngle = qStart + localCenter - MathHelper.PiOver2;
                Vector2 dir = worldAngle.ToRotationVector2();
                Vector2 startPos = screenCenter + dir * ColumnInnerRadius;

                // 每根柱子错开相位的呼吸，避免整片一起亮灭
                float flicker = 0.86f + 0.14f * MathF.Sin(time * 5.2f + i * 1.7f + quadrant * 2.3f);

                Color baseColor = SectorColor;
                // 重色（攻击区）→ 轻色（安全区）：同色相，只降浓度
                float aGlow = (heavy ? 0.16f : 0.05f) * strength * flicker * opacity;
                float aBody = (heavy ? 0.40f : 0.12f) * strength * flicker * opacity;
                float aCore = (heavy ? 0.32f : 0.06f) * strength * flicker * opacity;

                DrawBar(strip, startPos, worldAngle, origin, barLength, arcWidth, 0.92f, 1.00f, baseColor, aGlow);
                DrawBar(strip, startPos, worldAngle, origin, barLength, arcWidth, 0.52f, 0.96f, baseColor, aBody);
                DrawBar(strip, startPos, worldAngle, origin, barLength, arcWidth, 0.20f, 0.82f,
                    Color.Lerp(baseColor, Color.White, 0.55f), aCore);
            }

            // 象限起点 + 场地对角线分界 + 当前扫过前沿：三条细亮线（跟着一起淡出）
            DrawFrontier(strip, screenCenter, origin, arcWidth, barLength,
                qStart - MathHelper.PiOver2, new Color(255, 200, 255), 0.22f * opacity);
            DrawFrontier(strip, screenCenter, origin, arcWidth, barLength,
                qStart + _quadrantSplits[quadrant] - MathHelper.PiOver2, new Color(255, 235, 255), 0.55f * opacity);
            DrawFrontier(strip, screenCenter, origin, arcWidth, barLength,
                qStart + swept - MathHelper.PiOver2, new Color(255, 255, 255), 0.62f * opacity);
        }
        catch (Exception ex)
        {
            if (!_loggedDrawFailed)
            {
                _loggedDrawFailed = true;
                ModLoader.GetMod("Luxcinder")?.Logger.Info($"[WarningSector] column draw failed: {ex.GetType().Name}");
            }
        }
        finally
        {
            try { _batch.End(); } catch { }
        }
    }

    private static void DrawBar(Texture2D strip, Vector2 startPos, float worldAngle, Vector2 origin,
        float barLength, float arcWidth, float widthFrac, float lengthFrac, Color color, float alpha)
    {
        if (alpha <= 0.002f)
            return;

        float width = arcWidth * widthFrac;
        float length = barLength * lengthFrac;
        if (width <= 0.5f || length <= 1f)
            return;

        Vector2 scale = new(length / strip.Width, width / strip.Height);
        _batch.Draw(strip, startPos, null, color * alpha, worldAngle, origin, scale, SpriteEffects.None, 0f);
    }

    private static void DrawFrontier(Texture2D strip, Vector2 screenCenter, Vector2 origin,
        float arcWidth, float barLength, float worldAngle, Color color, float alpha)
    {
        Vector2 dir = worldAngle.ToRotationVector2();
        Vector2 startPos = screenCenter + dir * ColumnInnerRadius;
        Vector2 scale = new(barLength / strip.Width, (arcWidth * 0.10f) / strip.Height);
        _batch.Draw(strip, startPos, null, color * alpha, worldAngle, origin, scale, SpriteEffects.None, 0f);
    }
}
