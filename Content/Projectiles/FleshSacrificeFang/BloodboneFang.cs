using Luxcinder.Content.Buffs;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Projectiles.FleshSacrificeFang;

/// <summary>
/// 血唤骨杖的飞行血牙（2026-11-21，DxP）：AI 随同种血牙数量分三档。
/// <list type="bullet">
/// <item>1 只 · 独牙：直扑最近目标；</item>
/// <item>2 只 · 交替换位：分站玩家两侧，48 帧一换位，上阵那只直扑、另一只压阵；</item>
/// <item>3 只 · 三角血轮：以 120° 环绕玩家慢旋，每 24 帧换一只脱离阵型突刺；</item>
/// <item>4 只以上：血轮按人数均分环位（90° / 72° …），环径略放大、转速略加快，依旧轮流突刺。</item>
/// </list>
/// <para>突刺是"锁存"的：起飞后一直追到命中/超时（<see cref="StrikeDuration"/>）才收兵，</para>
/// 不会因为一次没咬着就立刻回位。
/// </summary>
public sealed class BloodboneFang : ModProjectile
{
    private const int PairCycle = 96;       // 两只：96 帧一个完整轮换（各 48 帧）
    private const float OrbitRadius = 92f;

    // 突刺改成"锁存"状态：起飞后就一直追到命中 / 超时才收兵回位，
    // 不再按固定窗口打一下就回来（以前追不上远处目标就白跑一趟，很傻）。
    private const int StrikeWindow = 24;    // 轮换里每个 slot 的起飞时机（帧）
    private const int StrikeDuration = 90;  // 单次突刺最多追 1.5 秒
    private const int StrikeCooldown = 24;  // 收兵后回位冷却

    public override string Texture => "Luxcinder/Content/Items/BOSS_Booty/FleshSacrificeFang/Bloodfang";

    public override void SetStaticDefaults()
    {
        Main.projPet[Type] = true;
        ProjectileID.Sets.MinionSacrificable[Type] = true;
        ProjectileID.Sets.MinionTargettingFeature[Type] = true;
        ProjectileID.Sets.CultistIsResistantTo[Type] = true;
    }

    public override void SetDefaults()
    {
        Projectile.width = 24;
        Projectile.height = 24;
        Projectile.friendly = true;
        Projectile.minion = true;
        Projectile.netImportant = true;
        Projectile.minionSlots = 1f;
        Projectile.DamageType = DamageClass.Summon;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = 2;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 30;
    }

    public override bool MinionContactDamage() => true;

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        int buff = ModContent.BuffType<BloodboneFangBuff>();
        if (!owner.active || owner.dead || !owner.HasBuff(buff))
        {
            if (owner.dead) owner.ClearBuff(buff);
            Projectile.Kill();
            return;
        }
        Projectile.timeLeft = 2;

        if (Projectile.owner == Main.myPlayer)
        {
            if (Vector2.DistanceSquared(Projectile.Center, owner.Center) > 1600f * 1600f)
            {
                Projectile.Center = owner.Center;
                Projectile.velocity = Vector2.Zero;
                Projectile.netUpdate = true;
            }

            int targetIndex = FindTarget(owner);
            if (Projectile.ai[0] != targetIndex + 1)
            {
                Projectile.ai[0] = targetIndex + 1;
                Projectile.netUpdate = true;
            }
        }

        int index = (int)Projectile.ai[0] - 1;
        NPC target = index >= 0 && index < Main.maxNPCs && Main.npc[index].CanBeChasedBy()
            ? Main.npc[index] : null;
        Projectile.friendly = target != null;

        int count = Math.Max(1, CountFangs(owner));
        int tier = Math.Min(count, 3);
        int slot = ResolveSlot(owner, count);

        // 突刺锁存：ai[1] = 剩余突刺帧，ai[2] = 回位冷却帧
        if (Projectile.ai[2] > 0f)
            Projectile.ai[2] -= 1f;

        if (Projectile.ai[1] > 0f)
        {
            Projectile.ai[1] -= 1f;
            if (Projectile.ai[1] <= 0f || target == null)
            {
                Projectile.ai[1] = 0f;
                Projectile.ai[2] = StrikeCooldown;
                Projectile.netUpdate = true;
            }
        }
        else if (target != null && Projectile.ai[2] <= 0f && ShouldStartStrike(slot, count, tier))
        {
            Projectile.ai[1] = StrikeDuration;
            Projectile.netUpdate = true;
        }

        bool hunting = Projectile.ai[1] > 0f;

        switch (tier)
        {
            case 1:
                AiSolo(owner, target, hunting);
                break;
            case 2:
                AiPair(owner, target, slot, hunting);
                break;
            default:
                AiTrio(owner, target, slot, count, hunting);
                break;
        }

        if (Projectile.velocity.LengthSquared() > 0.1f)
            Projectile.rotation = Projectile.velocity.ToRotation() + MathHelper.PiOver4;
    }

    /// <summary>1 只：直扑目标，没目标就贴着主人待机。</summary>
    private void AiSolo(Player owner, NPC target, bool hunting)
    {
        if (hunting && target != null)
        {
            Steer(AimPoint(target), 13f, 9f);
            return;
        }

        Vector2 resting = owner.Center + new Vector2(-owner.direction * 48f, -56f);
        Steer(resting, 8f, 14f);
    }

    /// <summary>2 只：分站两侧待命，轮换上阵扑咬，另一只压在目标侧后。</summary>
    private void AiPair(Player owner, NPC target, int slot, bool hunting)
    {
        float side = slot == 0 ? -1f : 1f;

        if (hunting && target != null)
        {
            Steer(AimPoint(target), 13f, 9f);
            return;
        }

        Vector2 post = target != null
            ? owner.Center
                + (target.Center - owner.Center).SafeNormalize(Vector2.UnitX) * 74f
                + new Vector2(side * 22f, -56f)
            : owner.Center + new Vector2(side * 60f, -52f + GetBob(slot, 0.06f) * 8f);

        Steer(post, 9f, 12f);
    }

    /// <summary>
    /// 3 只及以上：结成三角血轮环绕玩家，轮流脱离阵型突刺。
    /// 超过 3 只时环上均分（120° → 90° → 72° …），环径略放大、转速略加快，不会挤在一起抢同一个阵位。
    /// </summary>
    private void AiTrio(Player owner, NPC target, int slot, int count, bool hunting)
    {
        int extra = Math.Max(0, count - 3);
        float spin = Main.GameUpdateCount * (0.022f + 0.004f * extra);
        float angle = spin + MathHelper.TwoPi * slot / Math.Max(1, count);
        float radius = OrbitRadius + Math.Min(extra, 6) * 12f;
        Vector2 orbit = owner.Center + angle.ToRotationVector2() * radius;

        if (hunting && target != null)
        {
            Steer(AimPoint(target), 14f, 8f);
            return;
        }

        // 目标贴近血轮时阵位额外外旋一点，看起来像血轮在绞
        Vector2 destination = target != null && Vector2.Distance(orbit, target.Center) < 260f
            ? orbit + (angle + MathHelper.PiOver2).ToRotationVector2() * 26f
            : orbit;

        Steer(destination, 9f, 12f);
    }

    /// <summary>轮到哪只起飞：独牙随时可以；两只 48 帧一换；三只以上每人 24 帧。</summary>
    private static bool ShouldStartStrike(int slot, int count, int tier)
    {
        if (tier == 1)
            return true;

        if (tier == 2)
            return (int)(Main.GameUpdateCount % PairCycle / (PairCycle / 2)) == slot;

        int cycle = Math.Max(1, count) * StrikeWindow;
        return (int)(Main.GameUpdateCount % cycle / StrikeWindow) == slot;
    }

    /// <summary>预判瞄准点：目标在跑就往前带一点，别永远追着屁股跑。</summary>
    private static Vector2 AimPoint(NPC target)
    {
        Vector2 lead = target.velocity;
        if (lead.LengthSquared() > 144f) // 速度超过 12 就截断，免得瞄准点甩飞
            lead = lead.SafeNormalize(Vector2.Zero) * 12f;
        return target.Center + lead * 6f;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        // 咬到了：结束这次突刺，回位冷却后再来
        if (Projectile.ai[1] > 0f)
        {
            Projectile.ai[1] = 0f;
            Projectile.ai[2] = StrikeCooldown;
            Projectile.netUpdate = true;
        }
    }

    /// <summary>朝目标点阻尼转向：responsiveness 越大越黏原速度（惯性/柔和度）。</summary>
    private void Steer(Vector2 destination, float speed, float responsiveness)
    {
        Vector2 offset = destination - Projectile.Center;
        Vector2 desired = offset.SafeNormalize(Vector2.Zero)
            * MathHelper.Min(speed, offset.Length() * 0.12f);
        Projectile.velocity = (Projectile.velocity * responsiveness + desired) / (responsiveness + 1f);
    }

    private static float GetBob(int slot, float speed)
        => MathF.Sin((Main.GameUpdateCount + slot * 45u) * speed);

    /// <summary>同类型血牙总数，决定 AI 档位。</summary>
    private static int CountFangs(Player owner)
        => owner.ownedProjectileCounts[ModContent.ProjectileType<BloodboneFang>()];

    /// <summary>按 whoAmI 顺序取稳定阵位，保证同屏血牙 slot 不重复。</summary>
    private int ResolveSlot(Player owner, int count)
    {
        int slot = 0;
        for (int i = 0; i < Projectile.whoAmI; i++)
        {
            Projectile other = Main.projectile[i];
            if (other.active && other.type == Projectile.type && other.owner == owner.whoAmI)
                slot++;
        }
        return count > 0 ? slot % count : 0;
    }

    private int FindTarget(Player owner)
    {
        if (owner.HasMinionAttackTargetNPC)
        {
            int designated = owner.MinionAttackTargetNPC;
            if (designated >= 0 && designated < Main.maxNPCs && IsTargetInRange(Main.npc[designated], owner))
                return designated;
        }

        int result = -1;
        float nearest = 700f * 700f;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            float distance = Vector2.DistanceSquared(Projectile.Center, npc.Center);
            if (distance < nearest && IsTargetInRange(npc, owner))
            {
                result = i;
                nearest = distance;
            }
        }
        return result;
    }

    private bool IsTargetInRange(NPC npc, Player owner)
        => npc.CanBeChasedBy() && Vector2.DistanceSquared(npc.Center, owner.Center) < 1000f * 1000f
            && Collision.CanHitLine(Projectile.position, Projectile.width, Projectile.height,
                npc.position, npc.width, npc.height);
}
