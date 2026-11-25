using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Common.Graphics;
using Luxcinder.Common.Systems;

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
    private static float _bedGrowth;
    private static int _bedPhase = -1;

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

    /// <summary>占位标记：每条花丛带画一圈红色矩形边框（物块之上）。</summary>
    public override void PostDrawTiles()
    {
        if (Main.dedServ || Main.gameMenu)
            return;

        // 360° 预警柱体扇面（挂在已注册系统里，热重载可直接生效）
        WarningSectorFx.DrawActive();

        if (FindNucleus() is null)
            return;

        if (_groups.Count == 0)
            return;

        GraphicsDevice device = Main.instance.GraphicsDevice;
        if (_batch is null || _batch.IsDisposed || _batch.GraphicsDevice != device)
            _batch = new SpriteBatch(device);

        Texture2D pixel = TextureAssets.MagicPixel.Value;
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
