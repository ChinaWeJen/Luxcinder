using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Effects;

/// <summary>
/// 激光命中点的反馈：熔岩尘 + 反向飞散余烬。
/// <para>
/// 贴花层（LuxSR <c>DecalSystem</c>）已移除，这里只保留纯 dust 的命中反馈，
/// 不再往世界空间累积灼痕。
/// </para>
/// </summary>
public sealed class LaserImpactFeedback : ModSystem
{
    private const bool Enabled = true;

    public override bool IsLoadingEnabled(Mod mod) => Enabled && !Main.dedServ;

    /// <summary>命中点的岩浆溅射（糊一团熔岩尘 + 反向飞散余烬）。</summary>
    public static void MeltImpact(Vector2 hitWorld, Vector2 direction)
    {
        if (!Enabled || Main.dedServ)
            return;

        Vector2 pos = hitWorld
            + direction * Main.rand.NextFloat(4f, 26f)
            + Main.rand.NextVector2Circular(10f, 10f);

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
}
