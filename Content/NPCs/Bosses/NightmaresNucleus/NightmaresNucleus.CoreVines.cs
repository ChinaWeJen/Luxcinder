using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Content.NPCs;
using Luxcinder.Content.Projectiles.Bosses.NightmaresNucleusProjectiles;

namespace Luxcinder.Content.NPCs.Bosses.NightmaresNucleus;

/// <summary>
/// 梦魇核心 · 十字藤蔓（三连轮）。
/// <para>
/// 30f 预警后依次射出三轮、每轮 4 根藤：
/// <list type="number">
/// <item>十字（0°/90°/180°/270°），抽长期间整排顺时针偏转 45°；</item>
/// <item>X 字（45° 起），逆时针偏转 45°；</item>
/// <item>十字（回 0° 起），顺时针偏转 45°。</item>
/// </list>
/// 每轮射程比上一轮长 35%（420 / 567 / 714）。
/// 新案：扫角 15° → 45°，角速度与伸出速度各 ×0.5（伸出 14f → 28f，整段扫掠 84f）。
/// 藤本体复用 <see cref="NightmareFlowerVine"/> 的核心模式（自绘 + NightmareVine.fx）。
/// </para>
/// </summary>
public partial class NightmaresNucleus
{
    private const int CoreVineRounds = 3;
    private const int CoreVinePerRound = 4;

    /// <summary>每轮扫过的角度：45°。</summary>
    private const float CoreVineSweepRadians = MathHelper.PiOver4;

    /// <summary>单根藤的完整寿命：30f 预警 + 84f 扫掠（含前 28f 伸出）+ 5f 停驻 + 12f 收回。</summary>
    private const int CoreVineLifeTicks = 131;

    /// <summary>两轮之间的起手间隔（上一轮收完 + 18f 喘息）。</summary>
    private const int CoreVineRoundInterval = CoreVineLifeTicks + 18;

    private const int CoreVineTotalTicks =
        CoreVineRoundInterval * (CoreVineRounds - 1) + CoreVineLifeTicks + 12;

    private int _coreVineTimer;
    private int _coreVineSpawnedRounds;

    private void BeginCoreVines()
    {
        _coreVineTimer = 0;
        _coreVineSpawnedRounds = 0;

        Mod.Logger.Info($"[CoreVines] begin at {NPC.Center} phase={_combatPhase}");

        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        SpawnCoreVineRound(0);
        _coreVineSpawnedRounds = 1;
    }

    private void UpdateCoreVines()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        _coreVineTimer++;

        if (_coreVineSpawnedRounds < CoreVineRounds
            && _coreVineTimer >= _coreVineSpawnedRounds * CoreVineRoundInterval)
        {
            SpawnCoreVineRound(_coreVineSpawnedRounds);
            _coreVineSpawnedRounds++;
        }

        if (_coreVineTimer >= CoreVineTotalTicks)
            CompleteDirectorAttack();
    }

    private void SpawnCoreVineRound(int round)
    {
        Vector2 origin = GetLaserOrigin();

        // 0 = 十字、1 = X 字、2 = 十字
        float offset = round == 1 ? MathHelper.PiOver4 : 0f;

        // 屏幕空间正角 = 顺时针：顺 → 逆 → 顺
        float sweep = round == 1 ? -CoreVineSweepRadians : CoreVineSweepRadians;

        // 每轮射程递增
        float length = 420f * (1f + round * 0.35f);

        int damage = NPCUtils.DifficultyValue(50, 70, 100);
        int vineType = ModContent.ProjectileType<NightmareFlowerVine>();

        for (int i = 0; i < CoreVinePerRound; i++)
        {
            float angle = offset + MathHelper.PiOver2 * i;
            var vine = Projectile.NewProjectileDirect(
                NPC.GetSource_FromAI(),
                origin,
                angle.ToRotationVector2(),
                vineType,
                damage,
                0f);

            if (vine.ModProjectile is NightmareFlowerVine flowerVine)
                flowerVine.BindCoreVine(NPC.whoAmI, angle, sweep, length);
        }
    }

    /// <summary>攻击被中断时清掉还没收完的核心藤蔓。</summary>
    private void ClearCoreVines()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        int vineType = ModContent.ProjectileType<NightmareFlowerVine>();
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile projectile = Main.projectile[i];
            if (!projectile.active || projectile.type != vineType)
                continue;
            if ((int)projectile.ai[2] != NPC.whoAmI + 1 || projectile.ai[1] == 0f)
                continue;
            projectile.Kill();
        }
    }
}
