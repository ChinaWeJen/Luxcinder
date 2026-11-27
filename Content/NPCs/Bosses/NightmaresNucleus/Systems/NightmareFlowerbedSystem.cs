using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Common.Graphics;
using Luxcinder.Common.Graphics.Vfx;
using Luxcinder.Common.Systems;
using Luxcinder.Assets.Register;
using Luxcinder.Content.NPCs.Bosses.NightmaresNucleus.LinkedEntities;
using Luxcinder.Content.Projectiles.Bosses.NightmaresNucleusProjectiles;

namespace Luxcinder.Content.NPCs.Bosses.NightmaresNucleus.Systems;

/// <summary>
/// 梦魇核心 V2 · 花丛**几何与判定**（视觉交给北巷子）。
/// <para>
/// 这里只负责：算出 4 条花丛带的世界矩形（上/下水平带 + 左右竖带）、踩上去挂 0.5s 酸性毒液、
/// 以及本体存活期间的场地夹回。
/// </para>
/// <para>
/// 【暂用占位】用**红色矩形边框**把每条花丛带的范围标出来，方便北巷子接手做正式美术。
/// 正式视觉到位后，把 <see cref="DrawRangeMarkers"/> 换成实际绘制即可，几何/判定都不用动。
/// </para>
/// </summary>
public sealed class NightmareFlowerbedSystem : ModSystem
{
    private const int MaxTrackedPlayers = 255;
    private const int MarkerThickness = 3;

    /// <summary>花丛从最小厚度蔓延到「半屏」所需时间（90 秒）。</summary>
    private const float BedGrowDurationTicks = 90f * 60f;

    private static readonly List<Rectangle> _segments = new();
    private static readonly List<Rectangle> _groups = new();
    private static readonly bool[] _wasInside = new bool[MaxTrackedPlayers];
    private static SpriteBatch _batch;

    // 诊断（临时）
    private static Effect _diagEffect;
    private static Texture2D _diagNoise;
    private static int _diagQuads;
    private static int _diagConfigureFails;
    private static uint _diagNextTick;
    private static float _bedGrowth;
    private static int _bedPhase = -1;
    private static int _flameHostIndex = -1;
    private static uint _flameDiagNextTick;
    private static string _solidDiag = string.Empty;
    private const float FlameUvScale = 420f;
    private static readonly List<LuxPrimitiveTrail.VertexPosition2DColorTexture> _flameVerts = new();
    private static readonly List<short> _flameIndices = new();

    public override void PostUpdateEverything()
    {
        if (Main.dedServ || Main.gameMenu)
            return;

        NightmaresNucleus nucleus = FindNucleus();
        if (nucleus is null)
        {
            // 本体没了（死亡/脱战/换世界）必须清空缓存，否则 GetFlowerbedDepth 会拿上一帧的
            // 花丛矩形继续判"玩家在花丛里" → 紫雾永远不淡出。
            ClearCaches();
            return;
        }

        UpdateBedGrowth(nucleus);
        nucleus.GetFlowerbedSegments(_segments, _groups, _bedGrowth);
        if (_segments.Count == 0)
            return;

        EnsureFlameHost(nucleus);

        UpdateFlowerBlueFlicker();

        Player player = Main.LocalPlayer;
        if (player is null || !player.active || player.dead)
            return;

        foreach (Rectangle segment in _segments)
        {
            if (player.Hitbox.Intersects(segment))
            {
                player.AddBuff(BuffID.Venom, NightmaresNucleus.FlowerbedVenomTicks);
                player.GetModPlayer<FlowerbedPoisonPlayer>().MarkInside();
                break;
            }
        }
    }

    /// <summary>
    /// 花丛蔓延：进新阶段清零，之后按时间推进到 1（半屏）。
    /// 该半场花全灭时**停住**（不清零）——花复活后从原来的厚度继续长。
    /// </summary>
    private static void UpdateBedGrowth(NightmaresNucleus nucleus)
    {
        int phase = nucleus.CombatPhase;
        if (phase != _bedPhase)
        {
            _bedPhase = phase;
            _bedGrowth = 0f;
        }

        bool top = nucleus.FlowerbedTopActive;
        bool bottom = nucleus.FlowerbedBottomActive;
        if (!top && !bottom)
        {
            _bedGrowth = 0f;
            return;
        }

        if (!nucleus.TryGetFlowerbedRatio(top, out float ratio) || ratio <= 0.01f)
            return;

        _bedGrowth = Math.Min(1f, _bedGrowth + 1f / BedGrowDurationTicks);
    }

    /// <summary>本体存在期间：从框内往外钻的玩家被夹回框内（4px 内缩）。</summary>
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

    /// <summary>临时：红框占位（正式表现换成紫焰，这里默认关掉）。</summary>
    private const bool DrawRangeMarkers = false;

    /// <summary>
    /// 紫焰是否走 shader。当前 false：这片场地的自定义背景/环境雾会吞掉
    /// SpriteBatch+Effect 的绘制（360 预警柱体踩过同一个坑），统一走自绘。
    /// </summary>
    private const bool UseFlameShader = true;

    /// <summary>是否在 PostDrawTiles 里画火焰（false = 交给宿主弹幕的 PreDraw，已验证可用）。</summary>
    private const bool DrawFlamesInPostDrawTiles = false;

    /// <summary>临时：用品红半透明矩形标出「外侧实心区」的实际位置。</summary>
    private const bool DebugSolidRects = false;

    /// <summary>临时对照：在花丛中心画一颗 BombardBurst 检验爆点（确认本层吃不吃自定义 effect）。</summary>
    private const bool DebugBurstProof = true;

    /// <summary>临时对照 A：纯 SpriteBatch 品红方块（不吃 effect），确认本层能画东西。</summary>
    private const bool DebugPlainRect = true;

    /// <summary>花丛紫焰：每条花丛带一团火，向四周溢出（花丛外面也烧）。</summary>
    public override void PostDrawTiles()
    {
        if (Main.dedServ || Main.gameMenu)
            return;

        // 360° 预警柱体扇面（挂在已注册系统里，热重载可直接生效）
        WarningSectorFx.DrawActive();

        LogFlowerbedDiag();

        if (FindNucleus() is null)
            return;

        if (_groups.Count == 0)
            return;

        GraphicsDevice device = Main.instance.GraphicsDevice;
        if (_batch is null || _batch.IsDisposed || _batch.GraphicsDevice != device)
            _batch = new SpriteBatch(device);

        Texture2D pixel = TextureAssets.MagicPixel.Value;

        // 火焰改由宿主弹幕 PreDraw 绘制（见 FlowerbedFlameHost），这里不再画 shader
        if (DrawFlamesInPostDrawTiles)
            DrawFlames(device, pixel);

        if (DebugSolidRects)
            DrawSolidRectsDebug();

        if (!DrawRangeMarkers)
            return;
        int screenX = (int)Main.screenPosition.X;
        int screenY = (int)Main.screenPosition.Y;
        Color red = new Color(255, 40, 40) * 0.95f;

        try
        {
            _batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
                DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);

            foreach (Rectangle group in _groups)
            {
                Rectangle r = new(group.X - screenX, group.Y - screenY, group.Width, group.Height);
                if (r.Width <= 2 || r.Height <= 2)
                    continue;

                _batch.Draw(pixel, new Rectangle(r.X, r.Y, r.Width, MarkerThickness), red);
                _batch.Draw(pixel, new Rectangle(r.X, r.Bottom - MarkerThickness, r.Width, MarkerThickness), red);
                _batch.Draw(pixel, new Rectangle(r.X, r.Y, MarkerThickness, r.Height), red);
                _batch.Draw(pixel, new Rectangle(r.Right - MarkerThickness, r.Y, MarkerThickness, r.Height), red);
            }
        }
        catch { }
        finally
        {
            try { _batch.End(); } catch { }
        }
    }

    /// <summary>临时诊断：每 2 秒打一行，确认花丛几何 / shader / 配置是否到位。</summary>
    private static void LogFlowerbedDiag()
    {
        uint now = Main.GameUpdateCount;
        if (now < _diagNextTick)
            return;

        _diagNextTick = now + 120;

        string effectState = _diagEffect is null
            ? "null"
            : _diagEffect.IsDisposed ? "disposed" : "ok";
        string noiseState = _diagNoise is null
            ? "null"
            : _diagNoise.IsDisposed ? "disposed" : "ok";

        Rectangle first = _groups.Count > 0 ? _groups[0] : Rectangle.Empty;
        ModLoader.GetMod("Luxcinder")?.Logger.Info(
            $"[Flowerbed] groups={_groups.Count} segs={_segments.Count} growth={_bedGrowth:0.00} " +
            $"effect={effectState} noise={noiseState} quads={_diagQuads} cfgFail={_diagConfigureFails} " +
            $"first=({first.X},{first.Y},{first.Width},{first.Height})");
    }

    /// <summary>
    /// 紫焰入口：默认走**自绘**（这片场地的自定义背景/环境雾会吞掉 SpriteBatch+Effect 的绘制，
    /// 之前 360 预警柱体、接力扇面都是这个坑）。shader 路径保留但默认关闭。
    /// </summary>
    private void DrawFlames(GraphicsDevice device, Texture2D pixel)
    {
        _diagQuads = 0;
        _diagConfigureFails = 0;

        if (UseFlameShader)
        {
            DrawFlamesShader(device, pixel);
            return;
        }

        DrawFlamesSprites();
    }

    /// <summary>
    /// 自绘紫焰：每条花丛带一排软带火舌（外焰紫 + 白热芯）+ 底部辉光 + 上升火星。
    /// 火舌位置左右各溢 26px，所以花丛外面也会被烧到。
    /// </summary>
    private void DrawFlamesSprites()
    {
        Texture2D strip = ProceduralNoises.SoftStripPremultiplied;
        Texture2D bloom = ProceduralNoises.SoftBloomCircleAdditive;
        if (strip is null || strip.IsDisposed || bloom is null || bloom.IsDisposed)
            return;

        _diagEffect = null;
        _diagNoise = strip;

        Matrix view = Main.GameViewMatrix.TransformationMatrix;
        float time = Main.GlobalTimeWrappedHourly;
        float intensity = 0.55f + 0.45f * _bedGrowth;
        Vector2 stripOrigin = new(0f, strip.Height * 0.5f);

        try
        {
            _batch.Begin(SpriteSortMode.Deferred, BlendState.Additive, SamplerState.LinearClamp,
                DepthStencilState.None, Main.Rasterizer, null, view);

            foreach (Rectangle group in _groups)
            {
                if (group.Width <= 4)
                    continue;

                float baseY = group.Bottom + 6f;
                float leftX = group.Left - 26f;

                // 底部辉光（贴着花丛带下沿）
                _batch.Draw(bloom,
                    new Vector2(group.Center.X - Main.screenPosition.X, baseY - Main.screenPosition.Y),
                    null, new Color(126, 62, 214) * (0.42f * intensity), 0f, bloom.Size() * 0.5f,
                    new Vector2((group.Width + 80f) / bloom.Width, 46f / bloom.Height),
                    SpriteEffects.None, 0f);

                int tongues = Math.Clamp(group.Width / 20, 8, 56);
                float span = group.Width + 52f;

                for (int i = 0; i < tongues; i++)
                {
                    float hash = Hash01(i * 3.7f);
                    float x = leftX + (i + 0.5f) / tongues * span;
                    float pulse = 0.5f + 0.5f * MathF.Sin(time * 4.6f + i * 1.7f + hash * 9f);
                    float height = (32f + 52f * pulse) * (0.75f + 0.45f * hash);
                    float width = 15f + 7f * MathF.Sin(time * 3.3f + i * 2.1f);
                    float sway = MathF.Sin(time * 3.9f + i * 1.3f + hash * 5f) * 0.16f;
                    Vector2 pos = new(x - Main.screenPosition.X, baseY - Main.screenPosition.Y);

                    // 外焰（紫）
                    _batch.Draw(strip, pos, null, new Color(142, 66, 226) * (0.34f * intensity),
                        -MathHelper.PiOver2 + sway, stripOrigin,
                        new Vector2(height / strip.Width, width / strip.Height), SpriteEffects.None, 0f);

                    // 内焰（偏白热，更窄更短）
                    _batch.Draw(strip, pos, null, new Color(236, 178, 255) * (0.30f * intensity),
                        -MathHelper.PiOver2 + sway * 0.7f, stripOrigin,
                        new Vector2(height * 0.62f / strip.Width, width * 0.42f / strip.Height),
                        SpriteEffects.None, 0f);

                    _diagQuads++;

                    // 火星：约 1/6 的火舌顶端飘一颗
                    if (hash > 0.83f)
                    {
                        float rise = MathF.Sin(time * 5.5f + i * 2.9f) * 12f;
                        Vector2 sparkPos = new(
                            pos.X + MathF.Sin(time * 2.7f + i) * 6f,
                            pos.Y - height - 6f - rise);
                        _batch.Draw(bloom, sparkPos, null,
                            new Color(232, 190, 255) * (0.5f * intensity), 0f, bloom.Size() * 0.5f,
                            7f / bloom.Width, SpriteEffects.None, 0f);
                    }
                }
            }
        }
        catch { }
        finally
        {
            try { _batch.End(); } catch { }
        }
    }

    private static float Hash01(float n)
    {
        float v = MathF.Sin(n * 127.1f + 31.7f) * 43758.5453f;
        return v - MathF.Floor(v);
    }

    /// <summary>shader 版：完全照抄"已验证可见"的写法（Projectile PreDraw + Main.spriteBatch）。</summary>
    private void DrawFlamesShader(GraphicsDevice device, Texture2D pixel)
    {
        Effect effect = ModContent.Request<Effect>("Luxcinder/Assets/Shaders/FlowerbedFlame",
            AssetRequestMode.ImmediateLoad).Value;
        Texture2D noise = LuxNoiseTextures.Soft;
        _diagEffect = effect;
        _diagNoise = noise;
        if (effect is null || effect.IsDisposed || noise is null || noise.IsDisposed)
        {
            DrawFlamesSprites();
            return;
        }

        Matrix view = Main.GameViewMatrix.TransformationMatrix;
        Matrix projection = Matrix.CreateOrthographicOffCenter(
            0f, device.Viewport.Width, device.Viewport.Height, 0f, 0f, 1f);

        float time = Main.GlobalTimeWrappedHourly;
        float intensity = 0.55f + 0.45f * _bedGrowth;
        Vector3 main = new Color(214, 150, 255).ToVector3();
        Vector3 secondary = new Color(74, 22, 138).ToVector3();

        const float spillX = 26f;
        const float spillTop = 90f;
        const float spillBottom = 8f;

        SpriteBatch sb = Main.spriteBatch;

        // PostDrawTiles 进来时 vanilla 的批已经 End 了，这里只能 Begin，不能先 End
        sb.Begin(SpriteSortMode.Immediate, BlendState.Additive, SamplerState.LinearClamp,
            DepthStencilState.None, Main.Rasterizer, null, view);

        try
        {
            foreach (Rectangle group in _groups)
            {
                float width = group.Width + spillX * 2f;
                float height = group.Height + spillTop + spillBottom;
                if (width <= 4f || height <= 4f)
                    continue;

                Vector2 size = new(width, height);
                if (!VfxMaterials.TryConfigureSpriteField(effect,
                        new SpriteFieldMaterial(intensity, size, main, secondary),
                        view * projection, time))
                {
                    _diagConfigureFails++;
                    continue;
                }

                _diagQuads++;

                effect.CurrentTechnique.Passes[0].Apply();
                device.Textures[1] = noise;
                device.SamplerStates[1] = SamplerState.LinearWrap;

                Vector2 drawPos = new(
                    group.Center.X - Main.screenPosition.X,
                    group.Bottom + spillBottom - Main.screenPosition.Y);

                sb.Draw(pixel, drawPos, null, Color.White, 0f, new Vector2(0.5f, 1f),
                    size, SpriteEffects.None, 0f);
            }

            // 临时对照：用"确实可见"的 BombardBurst shader 在花丛中心画一颗检验爆点。
            // 看得到 ⇒ 这一层的 SpriteBatch+Effect 没问题，问题在 FlowerbedFlame.fx；
            // 看不到 ⇒ 这一层根本不吃自定义 effect。
            if (DebugBurstProof && _groups.Count > 0)
            {
                Effect proof = LuxShader.BombardBurst;
                Texture2D proofNoise = LuxNoiseTextures.Soft;
                Rectangle first = _groups[0];
                Vector2 proofSize = new(220f, 220f);
                if (proof is { IsDisposed: false } && proofNoise is { IsDisposed: false }
                    && VfxMaterials.TryConfigureSpriteField(proof,
                        new SpriteFieldMaterial(MathHelper.Clamp(time % 1f, 0.05f, 1f), proofSize,
                            new Color(224, 132, 255).ToVector3(), new Color(122, 62, 200).ToVector3()),
                        view * projection, time))
                {
                    proof.CurrentTechnique.Passes[0].Apply();
                    device.Textures[1] = proofNoise;
                    device.SamplerStates[1] = SamplerState.LinearWrap;
                    sb.Draw(pixel,
                        new Vector2(first.Center.X - Main.screenPosition.X,
                            first.Center.Y - Main.screenPosition.Y),
                        null, Color.White, 0f, new Vector2(0.5f),
                        proofSize, SpriteEffects.None, 0f);
                }
            }
        }
        finally
        {
            sb.End();
            Main.pixelShader.CurrentTechnique.Passes[0].Apply();
        }
    }


    /// <summary>
    /// 花丛紫焰（primitive 版）：每根火舌用 <see cref="LuxPrimitiveTrail"/> + <c>LaserBeam.fx</c>。
    /// 这条"原始设备绘制"通路在场地里是验证可用的（激光/藤蔓都走它），
    /// 而 SpriteBatch + 自定义 Effect 在这片场地画不出来（纯 SpriteBatch 方块却可见）。
    /// </summary>
    internal static void DrawFlamesAt(Vector2 hostCenter)
    {
        if (Main.dedServ || Main.gameMenu || _groups.Count == 0)
            return;

        Effect effect = ModContent.Request<Effect>("Luxcinder/Assets/Shaders/FlowerbedFlameTrail",
            AssetRequestMode.ImmediateLoad).Value;
        if (effect is null || effect.IsDisposed)
            effect = LuxShader.LaserBeam;

        // 花纹吃专用「精神污染」噪声（同心环/螺旋/血管/眼窝），没有时退回通用噪声
        Texture2D pattern = ProceduralNoises.EldritchNoise;
        if (pattern is null || pattern.IsDisposed)
            pattern = LuxNoiseTextures.Soft;
        if (pattern is null || pattern.IsDisposed)
            pattern = ProceduralNoises.PixelationNoise;

        if (effect is not { IsDisposed: false } || pattern is null || pattern.IsDisposed)
            return;

        Matrix view = Main.GameViewMatrix.TransformationMatrix;
        float time = Main.GlobalTimeWrappedHourly;
        float intensity = 0.55f + 0.45f * _bedGrowth;

        // 配色方案：0 = 蓝紫（邻近色） / 1 = 黄紫（互补色）
        const int PaletteScheme = 0;
        Color hotColor;
        Color midColor;
        Color tipColor;
        Vector3 accent;
        float accentMode;
        if (PaletteScheme == 0)
        {
            hotColor = new Color(150, 160, 255);
            midColor = new Color(96, 110, 235);
            tipColor = new Color(60, 70, 180);
            accent = new Color(40, 50, 140).ToVector3();
            accentMode = 0f;   // 花纹变黑
        }
        else
        {
            hotColor = new Color(190, 105, 255);
            midColor = new Color(136, 62, 210);
            tipColor = new Color(90, 40, 150);
            accent = new Color(255, 214, 92).ToVector3();
            accentMode = 1f;   // 花纹混入黄
        }

        SpriteBatch sb = Main.spriteBatch;
        sb.End();

        int drawn = 0;
        try
        {
            // 实体块：一次性提交所有分段，UV.x 用**世界坐标**换算 ⇒ 纹理横向连续、不在每段重开
            drawn = DrawSolidMass(effect, pattern, Main.instance.GraphicsDevice, time, intensity,
                midColor, hotColor, accent, accentMode);
        }
        finally
        {
            sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
                DepthStencilState.None, Main.Rasterizer, null, view);
        }

        LogFlameDiag(drawn);
    }

    /// <summary>
    /// 把所有花丛分段一次画成实心块：UV.x 用世界 X / 固定像素尺度换算，
    /// 所以横向纹理是连续的（不会每段重新从 0 开始）。
    /// 顶点色自带纵向渐变：上沿冷白高光、下沿压暗。
    /// </summary>
    private static int DrawSolidMass(Effect effect, Texture2D pattern, GraphicsDevice device,
        float time, float intensity, Color bodyColor, Color rimColor, Vector3 accent, float accentMode)
    {
        if (_segments.Count == 0)
            return 0;

        const float UvScale = 420f;   // 每 420 世界像素重复一次纹理
        Vector2 arenaCenter;
        Rectangle arenaBounds = NightmarePlaceCorruptionGen.BuildingBounds;
        arenaCenter = arenaBounds == Rectangle.Empty
            ? Main.LocalPlayer.Center
            : arenaBounds.Center.ToVector2() * 16f;
        float minX = float.MaxValue;
        foreach (Rectangle s in _segments)
            if (s.Left < minX)
                minX = s.Left;
        minX -= 64f;

        List<LuxPrimitiveTrail.VertexPosition2DColorTexture> verts = _flameVerts;
        List<short> indices = _flameIndices;
        verts.Clear();
        indices.Clear();
        _solidDiag = string.Empty;

        Color topColor = rimColor * (0.95f * intensity);
        Color bottomColor = bodyColor * (0.70f * intensity);
        Color bodyFadeColor = bodyColor * (0.45f * intensity);

        foreach (Rectangle group in _groups)
        {
            if (group.Width <= 4 || group.Height <= 4)
                continue;

            bool horizontal = group.Width >= group.Height;
            if (_solidDiag.Length < 200)
                _solidDiag += $"[{(horizontal ? "H" : "V")} g={group.X},{group.Y},{group.Width},{group.Height} c={arenaCenter.X:0},{arenaCenter.Y:0}] ";
            // 外侧 = 远离场地中心的一侧
            bool outwardPositive = horizontal
                ? group.Center.Y > arenaCenter.Y
                : group.Center.X > arenaCenter.X;

            Color solidColor = new(150, 80, 215, 225);
            Color clearColor = new(rimColor.R, rimColor.G, rimColor.B, 0);

            // 实心带往外铺很远：外面那一圈本来被墙体/背景吃掉，靠大范围实心块才看得见
            const float SolidDepth = 4000f;   // 实心带铺到屏幕外，硬边永远看不见
            // 蔓延时内沿一格的过渡带：让新长出来的那一行从 0 渐入，而不是整行突然出现
            const float GrowthFade = 16f;
            // 实心核心厚度：再往外改为指数衰减到 0，避免出现一块方形硬边
            const float SolidCore = 130f;
            // 实心/渐变交界重叠量：让两段互相压进去，避免出现一条平直分界
            const float SeamBlend = 140f;     // 实心/渐变交界重叠（更大 = 更糊）
            // 端部羽化（横带沿 X、竖带沿 Y）
            const float EndFade = 420f;
            // 内沿渐变带宽度：固定宽度，随蔓延整体内移（不再把整条厚度当渐变）
            const float InnerFade = 420f;   // 端部羽化拉到极限：方块边界看不见为止

            if (horizontal)
            {
                float innerBottom = group.Bottom + GrowthFade;
                float innerTop = group.Top - GrowthFade;

                if (!outwardPositive)
                {
                    // 单层：外沿(实心) → 带沿(实心) → 渐变起点(实心) → 内沿(0)
                    AddFlowStrip(verts, indices, true, group,
                        group.Top - SolidDepth, group.Top, innerBottom - InnerFade, innerBottom, EndFade, solidColor);
                }
                else
                {
                    AddFlowStrip(verts, indices, true, group,
                        group.Bottom + SolidDepth, group.Bottom, innerTop + InnerFade, innerTop, EndFade, solidColor);
                }
            }
            else
            {
                // 纹理统一按世界 X 走（竖带也一样），保证整片往右同步移动
                float uTop = (group.Center.X - minX) / UvScale;
                float uBottom = uTop;
                // 竖带上下各延长 SolidDepth：和横带的实心区在转角处叠满，不留直角空缺
                float vTop = group.Top - SolidDepth;
                float vBottom = group.Bottom + SolidDepth;
                float halfSolid = SolidDepth * 0.5f;
                float innerLeft = group.Left - GrowthFade;
                float innerRight = group.Right + GrowthFade;
                float halfBandLeft = MathF.Max(4f, (group.Right - innerLeft) * 0.5f);
                float halfBandRight = MathF.Max(4f, (innerRight - group.Left) * 0.5f);

                if (!outwardPositive)
                {
                    // 竖带同样单层
                    AddFlowStrip(verts, indices, false, group,
                        group.Left - SolidDepth, group.Left, innerRight - InnerFade, innerRight, EndFade, solidColor);
                }
                else
                {
                    AddFlowStrip(verts, indices, false, group,
                        group.Right + SolidDepth, group.Right, innerLeft + InnerFade, innerLeft, EndFade, solidColor);
                }
            }
        }

        if (verts.Count == 0)
            return 0;

        Matrix projection = Matrix.CreateOrthographicOffCenter(
            0f, device.Viewport.Width, device.Viewport.Height, 0f, 0f, 1f);

        // 顶点是世界坐标 → 先减屏幕位置，再用正交投影直接到裁剪空间
        Vector2 offset = -Main.screenPosition;
        for (int i = 0; i < verts.Count; i++)
        {
            var v = verts[i];
            verts[i] = new(v.Position + offset, v.Color, new Vector2(v.TextureCoordinates.X, v.TextureCoordinates.Y), v.TextureCoordinates.Z);
        }

        if (!VfxMaterials.TryConfigurePrimitive(effect, projection, time))
            return 0;

        // 配色点缀（互补色用）：必须在 Apply 之前写入
        effect.Parameters["uAccent"]?.SetValue(accent);
        effect.Parameters["uAccentMode"]?.SetValue(accentMode);

        using var state = new VfxDeviceState(device, targets: false);
        device.RasterizerState = RasterizerState.CullNone;
        device.BlendState = BlendState.Additive;
        device.DepthStencilState = DepthStencilState.None;
        device.Textures[1] = pattern;
        device.SamplerStates[1] = SamplerState.LinearWrap;

        effect.CurrentTechnique.Passes[0].Apply();
        device.DrawUserIndexedPrimitives(PrimitiveType.TriangleList, verts.ToArray(), 0, verts.Count,
            indices.ToArray(), 0, indices.Count / 3);
        Main.pixelShader.CurrentTechnique.Passes[0].Apply();

        return verts.Count / 4;
    }

    private static void AddQuad(List<LuxPrimitiveTrail.VertexPosition2DColorTexture> verts,
        List<short> indices, float left, float right, float top, float bottom,
        float uL, float uR, float half, Color topColor, Color bottomColor)
    {
        float uvL = left / FlameUvScale;
        float uvR = right / FlameUvScale;
        float uvT = top / FlameUvScale;
        float uvB = bottom / FlameUvScale;
        float stamp = half;

        short i0 = (short)verts.Count;
        verts.Add(new(new Vector2(left, top), topColor, new Vector2(uvL, uvT), stamp));
        verts.Add(new(new Vector2(left, bottom), bottomColor, new Vector2(uvL, uvB), stamp));
        verts.Add(new(new Vector2(right, top), topColor, new Vector2(uvR, uvT), stamp));
        verts.Add(new(new Vector2(right, bottom), bottomColor, new Vector2(uvR, uvB), stamp));

        indices.Add(i0);
        indices.Add((short)(i0 + 1));
        indices.Add((short)(i0 + 2));
        indices.Add((short)(i0 + 2));
        indices.Add((short)(i0 + 1));
        indices.Add((short)(i0 + 3));
    }

    private static Color ScaleAlpha(Color c, float a)
        => new(c.R, c.G, c.B, (int)MathHelper.Clamp(c.A * a, 0f, 255f));

    /// <summary>
    /// 横向两端羽化：把长带拆成「左渐入 / 中段 / 右渐出」，消除带子两端的直角硬边（紫色长方格）。
    /// </summary>
    private static void AddQuadFaded(List<LuxPrimitiveTrail.VertexPosition2DColorTexture> verts,
        List<short> indices, float left, float right, float top, float bottom,
        float half, Color topColor, Color bottomColor, float fadePx)
    {
        if (right - left <= fadePx * 2f + 8f)
        {
            AddQuad(verts, indices, left, right, top, bottom, 0f, 0f, half, topColor, bottomColor);
            return;
        }

        float l2 = left + fadePx;
        float r2 = right - fadePx;

        AddQuadC(verts, indices, left, l2, top, bottom, half,
            ScaleAlpha(topColor, 0f), ScaleAlpha(bottomColor, 0f), topColor, bottomColor);
        AddQuadC(verts, indices, l2, r2, top, bottom, half,
            topColor, bottomColor, topColor, bottomColor);
        AddQuadC(verts, indices, r2, right, top, bottom, half,
            topColor, bottomColor, ScaleAlpha(topColor, 0f), ScaleAlpha(bottomColor, 0f));
    }

    /// <summary>竖向两端羽化（竖带用）：把长条拆成「上渐入 / 中段 / 下渐出」。</summary>
    private static void AddQuadVFaded(List<LuxPrimitiveTrail.VertexPosition2DColorTexture> verts,
        List<short> indices, float left, float right, float top, float bottom,
        float half, Color leftColor, Color rightColor, float fadePx)
    {
        if (bottom - top <= fadePx * 2f + 8f)
        {
            AddQuadV(verts, indices, left, right, top, bottom, 0f, 0f, half, leftColor, rightColor);
            return;
        }

        float t2 = top + fadePx;
        float b2 = bottom - fadePx;

        AddQuadC(verts, indices, left, right, top, t2, half,
            ScaleAlpha(leftColor, 0f), leftColor, ScaleAlpha(rightColor, 0f), rightColor);
        AddQuadC(verts, indices, left, right, t2, b2, half,
            leftColor, leftColor, rightColor, rightColor);
        AddQuadC(verts, indices, left, right, b2, bottom, half,
            leftColor, ScaleAlpha(leftColor, 0f), rightColor, ScaleAlpha(rightColor, 0f));
    }

    /// <summary>
    /// 单层"实心→渐变"连续带：4 列 × 3 行顶点（外沿 / 带沿 / 内沿），
    /// 实心段 alpha 锁 1，渐变段由 1 线性降到 0；两端 90px 内再乘 X 方向羽化。
    /// </summary>
    private static void AddFlowStrip(List<LuxPrimitiveTrail.VertexPosition2DColorTexture> verts,
        List<short> indices, bool horizontal, Rectangle group,
        float farEdge, float bandEdge, float fadeEdge, float innerEdge, float fadePx,
        Color baseColor)
    {
        // 行（横截面）：外沿 α=1 → 带沿 α=1 → 渐变起点 α=1 → 内沿 α=0
        float[] rows = { farEdge, bandEdge, fadeEdge, innerEdge };
        float[] rowAlpha = { 1f, 1f, 1f, 0f };

        // 4 列（沿线方向），两端羽化
        float l0 = horizontal ? group.Left : group.Top;
        float l1 = horizontal ? group.Right : group.Bottom;
        float step = MathF.Min(fadePx, (l1 - l0) * 0.45f);
        float[] cols = { l0, l0 + step, l1 - step, l1 };
        float[] colFade = { 0f, 1f, 1f, 0f };

        short baseIndex = (short)verts.Count;

        for (int r = 0; r < rows.Length; r++)
        {
            for (int c = 0; c < 4; c++)
            {
                float alpha = baseColor.A / 255f * rowAlpha[r] * colFade[c];
                Color col = new(baseColor.R, baseColor.G, baseColor.B,
                    (int)MathHelper.Clamp(alpha * 255f, 0f, 255f));

                Vector2 pos = horizontal
                    ? new Vector2(cols[c], rows[r])
                    : new Vector2(rows[r], cols[c]);

                verts.Add(new(pos, col, new Vector2(pos.X / FlameUvScale, pos.Y / FlameUvScale), 8f));
            }
        }

        // (rows-1) 行带 × 3 段
        for (int r = 0; r < rows.Length - 1; r++)
        {
            for (int c = 0; c < 3; c++)
            {
                short i0 = (short)(baseIndex + r * 4 + c);
                short i1 = (short)(i0 + 1);
                short i2 = (short)(i0 + 4);
                short i3 = (short)(i0 + 5);

                indices.Add(i0);
                indices.Add(i2);
                indices.Add(i1);
                indices.Add(i1);
                indices.Add(i2);
                indices.Add(i3);
            }
        }
    }

    /// <summary>四角逐个给色的 quad。</summary>
    private static void AddQuadC(List<LuxPrimitiveTrail.VertexPosition2DColorTexture> verts,
        List<short> indices, float left, float right, float top, float bottom, float half,
        Color cLT, Color cLB, Color cRT, Color cRB)
    {
        float uvL = left / FlameUvScale;
        float uvR = right / FlameUvScale;
        float uvT = top / FlameUvScale;
        float uvB = bottom / FlameUvScale;

        short i0 = (short)verts.Count;
        verts.Add(new(new Vector2(left, top), cLT, new Vector2(uvL, uvT), half));
        verts.Add(new(new Vector2(left, bottom), cLB, new Vector2(uvL, uvB), half));
        verts.Add(new(new Vector2(right, top), cRT, new Vector2(uvR, uvT), half));
        verts.Add(new(new Vector2(right, bottom), cRB, new Vector2(uvR, uvB), half));

        indices.Add(i0);
        indices.Add((short)(i0 + 1));
        indices.Add((short)(i0 + 2));
        indices.Add((short)(i0 + 2));
        indices.Add((short)(i0 + 1));
        indices.Add((short)(i0 + 3));
    }

    private static void AddQuadV(List<LuxPrimitiveTrail.VertexPosition2DColorTexture> verts,
        List<short> indices, float left, float right, float top, float bottom,
        float uTop, float uBottom, float half, Color leftColor, Color rightColor)
    {
        float uvL = left / FlameUvScale;
        float uvR = right / FlameUvScale;
        float uvT = top / FlameUvScale;
        float uvB = bottom / FlameUvScale;
        float stamp = half;

        short i0 = (short)verts.Count;
        verts.Add(new(new Vector2(left, top), leftColor, new Vector2(uvL, uvT), stamp));
        verts.Add(new(new Vector2(left, bottom), leftColor, new Vector2(uvL, uvB), stamp));
        verts.Add(new(new Vector2(right, top), rightColor, new Vector2(uvR, uvT), stamp));
        verts.Add(new(new Vector2(right, bottom), rightColor, new Vector2(uvR, uvB), stamp));

        indices.Add(i0);
        indices.Add((short)(i0 + 1));
        indices.Add((short)(i0 + 2));
        indices.Add((short)(i0 + 2));
        indices.Add((short)(i0 + 1));
        indices.Add((short)(i0 + 3));
    }

    private static void LogFlameDiag(int drawn)
    {
        uint now = Main.GameUpdateCount;
        if (now < _flameDiagNextTick)
            return;

        _flameDiagNextTick = now + 120;
        Rectangle first = _groups.Count > 0 ? _groups[0] : Rectangle.Empty;
        ModLoader.GetMod("Luxcinder")?.Logger.Info(
            $"[Flowerbed] predraw groups={_groups.Count} drawn={drawn} growth={_bedGrowth:0.00} " +
            $"{_solidDiag} proof={DebugBurstProof} first=({first.X},{first.Y},{first.Width},{first.Height})");
    }

    /// <summary>是否还有花丛（宿主弹幕用它决定要不要自尽）。</summary>
    internal static bool HasFlowerbed() => _groups.Count > 0 && FindNucleus() is not null;

    /// <summary>保证场上恒有一只火焰宿主弹幕（挂在弹幕 PreDraw 上画火）。</summary>
    private void EnsureFlameHost(NightmaresNucleus nucleus)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        int type = ModContent.ProjectileType<FlowerbedFlameHost>();
        if (_flameHostIndex >= 0 && _flameHostIndex < Main.maxProjectiles)
        {
            Projectile existing = Main.projectile[_flameHostIndex];
            if (existing.active && existing.type == type)
            {
                existing.timeLeft = 2;
                return;
            }
        }

        Vector2 center = NightmarePlaceCorruptionGen.BuildingBounds == Rectangle.Empty
            ? nucleus.NPC.Center
            : NightmarePlaceCorruptionGen.BuildingBounds.Center.ToVector2() * 16f;

        Projectile host = Projectile.NewProjectileDirect(
            new EntitySource_Misc("LuxcinderFlowerbedFlame"),
            center,
            Vector2.Zero,
            type,
            0,
            0f);
        _flameHostIndex = host.whoAmI;
    }

    /// <summary>调试：把「外侧实心区」的矩形直接画成品红半透明块，用来确认真实位置。</summary>
    private void DrawSolidRectsDebug()
    {
        if (_groups.Count == 0)
            return;

        Rectangle bounds = NightmarePlaceCorruptionGen.BuildingBounds;
        Vector2 center = bounds == Rectangle.Empty
            ? Main.LocalPlayer.Center
            : bounds.Center.ToVector2() * 16f;

        Texture2D pixel = TextureAssets.MagicPixel.Value;
        if (pixel is null || pixel.IsDisposed)
            return;

        const float SolidDepth = 70f;

        try
        {
            _batch.Begin(SpriteSortMode.Deferred, BlendState.Additive, SamplerState.LinearClamp,
                DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);

            foreach (Rectangle group in _groups)
            {
                bool horizontal = group.Width >= group.Height;
                bool outwardPositive = horizontal
                    ? group.Center.Y > center.Y
                    : group.Center.X > center.X;

                float left, right, top, bottom;
                if (horizontal)
                {
                    left = group.Left;
                    right = group.Right;
                    if (!outwardPositive) { top = group.Top - SolidDepth; bottom = group.Top; }
                    else { top = group.Bottom; bottom = group.Bottom + SolidDepth; }
                }
                else
                {
                    top = group.Top;
                    bottom = group.Bottom;
                    if (!outwardPositive) { left = group.Left - SolidDepth; right = group.Left; }
                    else { left = group.Right; right = group.Right + SolidDepth; }
                }

                _batch.Draw(pixel,
                    new Rectangle((int)(left - Main.screenPosition.X), (int)(top - Main.screenPosition.Y),
                        (int)(right - left), (int)(bottom - top)),
                    new Color(255, 0, 255) * 0.7f);
            }
        }
        finally
        {
            try { _batch.End(); } catch { }
        }
    }

    /// <summary>
    /// 花长在花丛里时闪蓝光：花朵中心落在任一花丛分段内就给它加一盏脉动蓝灯
    /// （原版光照自带衰减，闪烁频率按花的 whoAmI 错开，避免整片同步闪）。
    /// </summary>
    private static void UpdateFlowerBlueFlicker()
    {
        if (Main.dedServ || _segments.Count == 0)
            return;

        int flowerType = ModContent.NPCType<NightmareFlower>();
        float time = Main.GlobalTimeWrappedHourly;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active || npc.type != flowerType)
                continue;

            Vector2 center = npc.Center;
            bool inside = false;
            foreach (Rectangle segment in _segments)
            {
                if (segment.Contains((int)center.X, (int)center.Y))
                {
                    inside = true;
                    break;
                }
            }

            if (!inside)
                continue;

            // 每朵花自己的相位；两档正弦叠加出"忽明忽灭"的闪
            float phase = i * 1.37f;
            float flicker = 0.55f + 0.45f * MathF.Sin(time * 9.5f + phase);
            flicker *= 0.75f + 0.25f * MathF.Sin(time * 23f + phase * 2.1f);

            Vector3 blue = new Vector3(0.16f, 0.38f, 0.85f) * (flicker * MathHelper.Clamp(npc.Opacity, 0f, 1f));
            Lighting.AddLight(center, blue);
            Lighting.AddLight(center + new Vector2(0f, -14f), blue * 0.6f);
        }
    }

    /// <summary>玩家在某条花丛带里的深度：0 = 内沿，1 = 外沿；不在带里返回 0。</summary>
    internal static float GetFlowerbedDepth(Vector2 center)
    {
        if (_groups.Count == 0)
            return 0f;

        Rectangle bounds = NightmarePlaceCorruptionGen.BuildingBounds;
        if (bounds == Rectangle.Empty)
            return 0f;

        float centerX = (bounds.Left + bounds.Right) * 8f;
        float centerY = (bounds.Top + bounds.Bottom) * 8f;
        float best = 0f;

        // 先确认玩家真的站在某段花丛上（段 = 实际空地），
        // 否则组的包围盒里的空洞/实心间隙也会被算成"在花丛里"而误触发紫雾。
        bool insideSegment = false;
        foreach (Rectangle segment in _segments)
        {
            if (segment.Contains((int)center.X, (int)center.Y))
            {
                insideSegment = true;
                break;
            }
        }

        if (!insideSegment)
            return 0f;

        foreach (Rectangle group in _groups)
        {
            if (group.Width <= 0 || group.Height <= 0)
                continue;
            if (!group.Contains((int)center.X, (int)center.Y))
                continue;

            bool vertical = group.Height > group.Width;
            bool outwardIsMax = vertical ? group.Center.X > centerX : group.Center.Y > centerY;

            float depth = vertical
                ? (outwardIsMax ? (center.X - group.Left) / group.Width : (group.Right - center.X) / group.Width)
                : (outwardIsMax ? (center.Y - group.Top) / group.Height : (group.Bottom - center.Y) / group.Height);

            best = MathF.Max(best, MathHelper.Clamp(depth, 0f, 1f));
        }

        return best;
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

    private static void ClearCaches()
    {
        _segments.Clear();
        _groups.Clear();
        _bedGrowth = 0f;
        _bedPhase = -1;
    }

    public override void OnWorldUnload()
    {
        ClearCaches();
        Array.Clear(_wasInside, 0, _wasInside.Length);
    }
}
