using System.Runtime.CompilerServices;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using LuxSR.Common.Graphics.Decals;

namespace Luxcinder.Content.Effects;

/// <summary>
/// 激光「灼烧」：把焦痕与岩浆残留写进 LuxSR 的**贴花累积层**，
/// 不再每帧维护实体/顶点列表。
/// <para>
/// 旧方案是 CPU 列表 + 每帧重画三层软带（暗焦痕/余烬/白热芯），寿命 110t；
/// 现在改成世界空间持久 RT：痕迹会跟着地形留在原地、数分钟后整体淡出，
/// 也没有 <c>MaxSweeps</c> 数量上限。
/// </para>
/// </summary>
public static class LaserScorchSystem
{
    private const bool Enabled = true;

    private static readonly Color ScorchColor = new(14, 2, 26);      // 暗焦痕
    private static readonly Color EmberColor = new(150, 62, 240);    // 紫罗兰余烬
    private static readonly Color HotCoreColor = new(235, 190, 255); // 白紫热芯

    private static bool DecalsAvailable => ModLoader.HasMod("LuxSR");

    /// <summary>登记一段光束扫过的区域（激光每帧调用，内部按 3t 节流）。</summary>
    public static void AddSweep(Vector2 start, Vector2 end, float width)
    {
        if (!Enabled || Main.dedServ || width <= 1f || !DecalsAvailable)
            return;

        StampSweep(start, end, width);
    }

    [JITWhenModsEnabled("LuxSR")]
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void StampSweep(Vector2 start, Vector2 end, float width)
    {
        // 焦痕：暗色宽带
        DecalSystem.StampLine(start, end, width * 1.1f, ScorchColor);

        // 余烬：沿线段叠一层亮的窄带
        DecalSystem.StampLine(start, end, width * 0.55f, EmberColor);
    }

    /// <summary>
    /// 沿光束丢岩浆团（Infernum SCal 的做法：靠团与团重叠连成一片）。
    /// 现在直接盖进贴花层，寿命由 <see cref="DecalSystem.FadeHalfLifeSeconds"/> 统一控制。
    /// </summary>
    public static void TraceSweepPoint(Vector2 origin, Vector2 unit, float length)
    {
        if (!Enabled || Main.dedServ || length <= 8f || !DecalsAvailable)
            return;

        float along = Main.rand.NextFloat(0.30f, 1.0f);
        Vector2 pos = origin + unit * (length * along)
            + Main.rand.NextVector2Circular(18f, 18f);

        float size = Main.rand.NextFloat(40f, 90f);
        StampScorch(pos, size, EmberColor * 0.9f);
    }

    /// <summary>命中点的岩浆溅射（糊一大团熔岩 + 反向飞散余烬）。</summary>
    public static void MeltImpact(Vector2 hitWorld, Vector2 direction)
    {
        if (!Enabled || Main.dedServ)
            return;

        Vector2 pos = hitWorld
            + direction * Main.rand.NextFloat(4f, 26f)
            + Main.rand.NextVector2Circular(10f, 10f);

        if (DecalsAvailable)
        {
            StampScorch(pos, Main.rand.NextFloat(50f, 110f), EmberColor * 0.85f);
            StampScorch(pos, Main.rand.NextFloat(20f, 45f), HotCoreColor * 0.8f);
        }

        if (Main.rand.NextBool(3))
        {
            Dust smoke = Dust.NewDustPerfect(
                pos + Main.rand.NextVector2Circular(18f, 18f),
                DustID.Smoke,
                new Vector2(Main.rand.NextFloat(-0.8f, 0.8f), -Main.rand.NextFloat(0.4f, 1.4f)),
                120,
                new Color(96, 82, 104),
                Main.rand.NextFloat(1.4f, 2.2f));
            smoke.noGravity = true;
        }

        if (Main.rand.NextBool(2))
        {
            Dust cinder = Dust.NewDustPerfect(
                pos + Main.rand.NextVector2Circular(12f, 12f),
                Main.rand.NextBool(4) ? DustID.PurpleTorch : DustID.Shadowflame,
                (-direction).RotatedByRandom(0.85f) * Main.rand.NextFloat(1.8f, 5.5f),
                80,
                default,
                Main.rand.NextFloat(0.9f, 1.5f));
            cinder.noGravity = true;
        }
    }

    [JITWhenModsEnabled("LuxSR")]
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void StampScorch(Vector2 position, float size, Color color)
        => DecalSystem.Stamp(position, size, color);
}
