using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Common.Graphics.Vfx;
using Luxcinder.Common.Systems;

namespace Luxcinder.Content.NPCs.Bosses.NightmaresNucleus.Systems;

/// <summary>
/// 梦魇核心 V2 · 花丛层 + 触碰挂酸性毒液 + 场地封闭。
/// <para>
/// 花丛是**世界坐标**的实体带：贴建筑黑框的顶沿/底沿（不跟屏幕走），只长在空地上（逐行空格分段）。
/// 贴图 <c>Assets/Textures/NightmareArena/FlowerbedThicket</c>（111.png），每条带叠 3 层：
/// 横向带沿 Y 错开、竖直带把贴图转 90° 沿 X 错开。
/// </para>
/// <para>
/// 绘制时机 = 墙壁之后、环境雾气之前（<see cref="NightmareArenaAtmosphereSystem"/> 同一个
/// <c>DrawTiles(behindTiles)</c> 缓存回调的最前面）⇒ 物块盖住它、雾气也盖住它。
/// 只用自己的 SpriteBatch，绝不碰 vanilla 的 spriteBatch 状态。
/// </para>
/// </summary>
public sealed class NightmareFlowerbedSystem : ModSystem
{
    private const int MaxTrackedPlayers = 255;
    private const string ThicketPath = "Luxcinder/Assets/Textures/NightmareArena/FlowerbedThicket";

    /// <summary>每条花丛带叠几层贴图（DxP 定的 3 层）。</summary>
    private const int ThicketLayers = 3;

    /// <summary>贴图缩放：花丛要"小而多"，把 111.png 缩小一半再密排。</summary>
    private const float ThicketScale = 0.5f;

    /// <summary>
    /// 是否在「墙壁之后、雾气之前」那个时机画。
    /// 那个时机 vanilla 的 spriteBatch 是开着的（雾气就是直接往里面 Draw 的），
    /// 所以这里也必须**直接用 Main.spriteBatch**、不开自己的批次——否则我们的批次先冲刷、
    /// vanilla 排队里更早的世界精灵随后冲刷，会把花丛整个盖掉（这就是之前"啥都不画"的原因）。
    /// </summary>
    private const bool DrawInUnderFogSlot = true;

    /// <summary>临时排查：两个时机都画一遍（洋红线 + 上层再加一份），确认哪条路真的出画面。</summary>
    private const bool DrawBothSlotsForDiagnosis = true;

    /// <summary>
    /// 花丛范围标识线（临时，交给北巷子对照用）：每条花丛带的**完整矩形边框**画成红线。
    /// 花丛本身后续由北巷子处理，这里只负责把范围标出来。
    /// </summary>
    private const bool DebugDrawGroupOutlines = true;

    /// <summary>层与层之间的错开距离（像素）。</summary>
    private const float ThicketLayerStep = 26f;

    private static readonly List<Rectangle> _segments = new();
    private static readonly List<Rectangle> _groups = new();
    private static readonly bool[] _wasInside = new bool[MaxTrackedPlayers];

    private static Texture2D _thicket;
    private static uint _thicketRetryAt;
    private static bool _thicketWarned;
    private static SpriteBatch _batch;
    private static uint _underFogTick = uint.MaxValue;
    private static uint _nextDiagTick;
    private static bool _loggedDraw;
    private static bool _loggedFallback;

    public override void PostUpdateEverything()
    {
        if (Main.dedServ || Main.gameMenu)
            return;

        NightmaresNucleus nucleus = FindNucleus();
        if (nucleus is null)
            return;

        nucleus.GetFlowerbedSegments(_segments);
        if (_segments.Count == 0)
            return;

        Player player = Main.LocalPlayer;
        if (player is null || !player.active || player.dead)
            return;

        foreach (Rectangle segment in _segments)
        {
            if (player.Hitbox.Intersects(segment))
            {
                player.AddBuff(BuffID.Venom, NightmaresNucleus.FlowerbedVenomTicks);
                break;
            }
        }
    }

    /// <summary>
    /// 封场地：本体存在期间，玩家从黑框内往外钻就被夹回框内。
    /// 只处理"上一帧在框内、这一帧出框"的情况，本来就在外面的玩家不强行拉进来。
    /// </summary>
    public override void PostUpdatePlayers()
    {
        if (Main.dedServ || Main.gameMenu)
            return;

        if (!IsBossPresent())
        {
            Array.Clear(_wasInside, 0, _wasInside.Length);
            return;
        }

        Rectangle bounds = NightmarePlaceCorruptionGen.BuildingBounds;
        if (bounds == Rectangle.Empty)
            return;

        const float inset = 4f;
        float left = bounds.Left * 16f + inset;
        float right = bounds.Right * 16f - inset;
        float top = bounds.Top * 16f + inset;
        float bottom = bounds.Bottom * 16f - inset;

        int count = Math.Min(Main.maxPlayers, _wasInside.Length);
        for (int i = 0; i < count; i++)
        {
            Player player = Main.player[i];
            if (player is null || !player.active || player.dead || player.ghost)
            {
                _wasInside[i] = false;
                continue;
            }

            Vector2 center = player.Center;
            bool inside = center.X >= left && center.X <= right && center.Y >= top && center.Y <= bottom;

            if (_wasInside[i] && !inside)
            {
                float nx = MathHelper.Clamp(center.X, left, right);
                float ny = MathHelper.Clamp(center.Y, top, bottom);
                player.Center = new Vector2(nx, ny);

                if (nx != center.X)
                    player.velocity.X = 0f;
                if (ny != center.Y)
                    player.velocity.Y = 0f;

                inside = true;
            }

            _wasInside[i] = inside;
        }
    }

    public override void Unload()
    {
        _thicket = null;
        _batch = null;
    }

    /// <summary>
    /// 由 <see cref="NightmareArenaAtmosphereSystem"/> 在「墙壁之后、环境雾气之前」调用。
    /// 这个时机保证花丛既被物块压住，也被雾气罩住。
    /// </summary>
    internal static void DrawUnderFog()
    {
        if (!DrawInUnderFogSlot)
            return;

        if (Main.dedServ || Main.gameMenu)
            return;

        NightmaresNucleus nucleus = FindNucleus();
        if (nucleus is null)
        {
            LogDiag("underfog", null, 0, 0);
            return;
        }

        nucleus.GetFlowerbedSegments(_segments, _groups);
        LogDiag("underfog", nucleus, _groups.Count, _segments.Count);
        if (_groups.Count == 0)
            return;

        if (DrawFlowerbed(nucleus, gameViewTransform: false, useVanillaBatch: true))
            _underFogTick = Main.GameUpdateCount;
    }

    /// <summary>
    /// 兜底：如果这一帧「墙后/雾前」那次绘制没跑（Hook 没被调用等），
    /// 就在物块之上再画一次。注意这里**不能**用"本帧已画过"的令牌去跳帧，
    /// 否则高帧率下 Draw 次数多于 Update 次数时会一帧画一帧不画 = 闪。
    /// </summary>
    public override void PostDrawTiles()
    {
        if (Main.dedServ || Main.gameMenu)
            return;

        if (!DrawBothSlotsForDiagnosis && _underFogTick == Main.GameUpdateCount)
            return;

        NightmaresNucleus nucleus = FindNucleus();
        if (nucleus is null)
            return;

        nucleus.GetFlowerbedSegments(_segments, _groups);
        if (_groups.Count == 0)
            return;

        if (!_loggedFallback)
        {
            _loggedFallback = true;
            ModLoader.GetMod("Luxcinder")?.Logger.Warn(
                $"[Flowerbed] under-fog pass missed this frame, drawing above tiles instead (groups={_groups.Count})");
        }

        DrawFlowerbed(nucleus, gameViewTransform: true, useVanillaBatch: false);
    }

    /// <summary>临时诊断：每 1.5 秒最多一行，用来定位'到底哪一步返回了'。</summary>
    private static void LogDiag(string where, NightmaresNucleus nucleus, int groups, int segs)
    {
        uint now = Main.GameUpdateCount;
        if (now < _nextDiagTick)
            return;

        _nextDiagTick = now + 90;
        Rectangle bounds = NightmarePlaceCorruptionGen.BuildingBounds;
        string first = groups > 0
            ? $"{_groups[0].X - (int)Main.screenPosition.X},{_groups[0].Y - (int)Main.screenPosition.Y} {_groups[0].Width}x{_groups[0].Height}"
            : "-";
        ModLoader.GetMod("Luxcinder")?.Logger.Info(
            $"[Flowerbed] diag({where}) nucleus={(nucleus != null)} eye={(nucleus?.IsEyeAwake ?? false)} " +
            $"groups={groups} segs={segs} tex={(GetThicket() != null)} hasArena={NightmarePlaceCorruptionGen.HasNebulaArena} " +
            $"bounds={bounds.X},{bounds.Y} {bounds.Width}x{bounds.Height} first(group)={first}");
    }

    /// <summary>
    /// 每条花丛带画 3 层 111.png：横向带沿 Y 错开叠，竖直带沿 X 错开叠（贴图旋转 90°）。
    /// </summary>
    private static bool DrawFlowerbed(NightmaresNucleus nucleus, bool gameViewTransform, bool useVanillaBatch)
    {
        Texture2D thicket = GetThicket();
        if (thicket is null || thicket.IsDisposed)
            return false;

        int bandTop = int.MaxValue;
        int bandBottom = int.MinValue;
        foreach (Rectangle group in _groups)
        {
            bandTop = Math.Min(bandTop, group.Top);
            bandBottom = Math.Max(bandBottom, group.Bottom);
        }

        if (bandBottom <= bandTop)
            return false;

        int screenX = (int)Main.screenPosition.X;
        int screenY = (int)Main.screenPosition.Y;

        if (!_loggedDraw)
        {
            _loggedDraw = true;
            ModLoader.GetMod("Luxcinder")?.Logger.Info(
                $"[Flowerbed] drawing groups={_groups.Count} segs={_segments.Count} tex={thicket.Width}x{thicket.Height} " +
                $"band={bandTop - screenY}..{bandBottom - screenY}");
        }

        Rectangle bounds = NightmarePlaceCorruptionGen.BuildingBounds;
        float boundsCenterX = bounds == Rectangle.Empty ? Main.screenPosition.X : (bounds.Left + bounds.Right) * 8f;
        float boundsCenterY = bounds == Rectangle.Empty ? Main.screenPosition.Y : (bounds.Top + bounds.Bottom) * 8f;
        Color tint = Color.White * 0.92f;

        // 早段时机（vanilla spriteBatch 开着）必须直接往它里面 Draw，否则会被排队中的世界精灵盖掉；
        // PostDrawTiles 时机则用专用 SpriteBatch，避免 Begin/End 配对问题。
        SpriteBatch batch;
        bool ownsBatch = false;
        if (useVanillaBatch)
        {
            batch = Main.spriteBatch;
        }
        else
        {
            if (_batch is null || _batch.IsDisposed || _batch.GraphicsDevice != Main.instance.GraphicsDevice)
                _batch = new SpriteBatch(Main.instance.GraphicsDevice);
            batch = _batch;
            batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
                DepthStencilState.None, Main.Rasterizer, null,
                gameViewTransform ? Main.GameViewMatrix.TransformationMatrix : Matrix.Identity);
            ownsBatch = true;
        }

        try
        {
            if (DebugDrawGroupOutlines)
            {
                Texture2D pixel = TextureAssets.MagicPixel.Value;
                Color red = new Color(255, 32, 32) * 0.95f;
                const int thickness = 3;

                foreach (Rectangle group in _groups)
                {
                    Rectangle r = new(group.X - screenX, group.Y - screenY, group.Width, group.Height);
                    if (r.Width <= 1 || r.Height <= 1)
                        continue;

                    // 完整矩形边框：上 / 下 / 左 / 右
                    batch.Draw(pixel, new Rectangle(r.X, r.Y, r.Width, thickness), red);
                    batch.Draw(pixel, new Rectangle(r.X, r.Bottom - thickness, r.Width, thickness), red);
                    batch.Draw(pixel, new Rectangle(r.X, r.Y, thickness, r.Height), red);
                    batch.Draw(pixel, new Rectangle(r.Right - thickness, r.Y, thickness, r.Height), red);
                }
            }

            foreach (Rectangle group in _groups)
            {
                if (group.Width <= 0 || group.Height <= 0)
                    continue;

                if (group.Height > group.Width)
                {
                    bool anchorRight = group.Center.X > boundsCenterX;
                    DrawVerticalThicket(batch, thicket, group, anchorRight, screenX, screenY, tint);
                }
                else
                {
                    bool anchorTop = group.Center.Y < boundsCenterY;
                    DrawHorizontalThicket(batch, thicket, group, anchorTop, screenX, screenY, tint);
                }
            }
        }
        finally
        {
            if (ownsBatch)
            {
                try { batch.End(); } catch { }
            }
        }

        return true;
    }

    /// <summary>水平花丛带：贴图缩小后沿 X 密排，沿 Y 叠 3 层（上排向下叠、下排向上叠）。</summary>
    private static void DrawHorizontalThicket(SpriteBatch batch, Texture2D tex, Rectangle group, bool anchorTop,
        int screenX, int screenY, Color tint)
    {
        int tileW = Math.Max(1, (int)(tex.Width * ThicketScale));
        int tileH = Math.Max(1, (int)(tex.Height * ThicketScale));

        for (int layer = 0; layer < ThicketLayers; layer++)
        {
            int anchorY = anchorTop
                ? group.Top + (int)(layer * ThicketLayerStep)
                : group.Bottom - tileH - (int)(layer * ThicketLayerStep);

            int srcX = (group.X + layer * 97) % tex.Width;
            if (srcX < 0)
                srcX += tex.Width;

            int x = group.Left;
            while (x < group.Right)
            {
                int width = Math.Min(tileW, group.Right - x);
                int srcWidth = Math.Max(1, (int)(width / ThicketScale));
                srcWidth = Math.Min(srcWidth, tex.Width - srcX);
                batch.Draw(tex,
                    new Rectangle(x - screenX, anchorY - screenY, width, tileH),
                    new Rectangle(srcX, 0, srcWidth, tex.Height),
                    tint);
                x += width;
                srcX = 0;
            }
        }
    }

    /// <summary>竖直花丛带：贴图旋转 90° 缩小后沿 Y 密排，沿 X 叠 3 层（贴着墙那侧往内长）。</summary>
    private static void DrawVerticalThicket(SpriteBatch batch, Texture2D tex, Rectangle group, bool anchorRight,
        int screenX, int screenY, Color tint)
    {
        int tileH = Math.Max(1, (int)(tex.Height * ThicketScale));
        int tileW = Math.Max(1, (int)(tex.Width * ThicketScale));

        for (int layer = 0; layer < ThicketLayers; layer++)
        {
            float px = anchorRight
                ? group.Right - layer * ThicketLayerStep
                : group.Left + tileH + layer * ThicketLayerStep;

            int srcX = (group.Top + layer * 97) % tex.Width;
            if (srcX < 0)
                srcX += tex.Width;

            int y = group.Top;
            while (y < group.Bottom)
            {
                int length = Math.Min(tileW, group.Bottom - y);
                int srcLength = Math.Max(1, (int)(length / ThicketScale));
                srcLength = Math.Min(srcLength, tex.Width - srcX);
                batch.Draw(tex,
                    new Vector2(px - screenX, y - screenY),
                    new Rectangle(srcX, 0, srcLength, tex.Height),
                    tint, MathHelper.PiOver2, new Vector2(srcX, 0f), ThicketScale, SpriteEffects.None, 0f);
                y += length;
                srcX = 0;
            }
        }
    }

    private static Texture2D GetThicket()
    {
        if (_thicket is { IsDisposed: false })
            return _thicket;

        if (Main.GameUpdateCount < _thicketRetryAt)
            return null;

        try
        {
            _thicket = ModContent.Request<Texture2D>(ThicketPath, AssetRequestMode.ImmediateLoad).Value;
            if (_thicket is null || _thicket.IsDisposed)
                throw new InvalidOperationException("texture not loaded");
        }
        catch (Exception ex)
        {
            _thicket = null;
            _thicketRetryAt = Main.GameUpdateCount + 60;
            if (!_thicketWarned)
            {
                _thicketWarned = true;
                ModLoader.GetMod("Luxcinder")?.Logger.Warn($"[Flowerbed] thicket texture unavailable: {ex.Message}");
            }
        }

        return _thicket;
    }

    private static bool IsBossPresent()
    {
        int type = ModContent.NPCType<NightmaresNucleus>();
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (npc.active && npc.type == type)
                return true;
        }

        return false;
    }

    private static NightmaresNucleus FindNucleus()
    {
        int type = ModContent.NPCType<NightmaresNucleus>();
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (npc.active && npc.type == type && npc.ModNPC is NightmaresNucleus nucleus)
                return nucleus;
        }

        return null;
    }
}
