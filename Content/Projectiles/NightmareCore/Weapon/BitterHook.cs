using System;
using System.Collections.Generic;
using Luxcinder.Assets.Register;
using Luxcinder.Content.Players;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Projectiles.NightmareCore.Weapon;

/// <summary>
/// 苦恨鞭子的右键血钩（2026-11-21，DxP）：
/// 出钩钩住普通敌人（固定 30 点伤害，Boss 无效）→ 再右键把它甩到身后 200° 松开；
/// 甩动途中撞上墙就提前脱手，并造成固定 60 点伤害。
/// 全程自绘：手到钩点一串骨节光点，不依赖新贴图。
/// </summary>
public sealed class BitterHook : ModProjectile
{
    public const int StateFlying = 0;
    public const int StateAttached = 1;
    public const int StateFlinging = 2;
    public const int StateRetracting = 3;

    public const int HookDamage = 30;
    public const int WallSlamDamage = 60;
    public const int FlingFrames = 22;
    public const int RetractFrames = 12;
    public const float FlingSweep = MathHelper.TwoPi * 200f / 360f;

    private const float MaxRangePixels = 30f * 16f;
    private const float BreakRangePixels = 40f * 16f;

    /// <summary>钩住后不甩会自动收回的时间（6 秒）。</summary>
    public const int AttachLifetimeFrames = 360;

    /// <summary>钩住时的“皮带长度”＝鞭子最大鞭打距离（30 格）。</summary>
    public const float TetherMaxPixels = 30f * 16f;

    public override string Texture => "Luxcinder/Content/Items/BOSS_Booty/NightmareCore/Bitter";

    public override void SetDefaults()
    {
        Projectile.width = 14;
        Projectile.height = 14;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Summon;
        Projectile.penetrate = -1;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = 26;
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead)
        {
            Projectile.Kill();
            return;
        }

        if (Projectile.ai[1] == StateRetracting)
        {
            UpdateRetract(owner);
            return;
        }

        if (Projectile.ai[1] == StateFlying)
        {
            Projectile.rotation = Projectile.velocity.ToRotation();

            // 扫掠补漏：高速钩子会从敌人身上"跳格"，命中就立刻钩住、立刻停
            if (TrySweepCatch(owner))
                return;

            float maxRange = BitterWhipPlayer.GetWhipRangePixels(owner) + 32f;
            if (Vector2.DistanceSquared(Projectile.Center, owner.Center) > maxRange * maxRange)
            {
                StartRetract();
                return;
            }

            if (Main.rand.NextBool(2))
            {
                Dust dust = Dust.NewDustDirect(Projectile.Center, 1, 1, DustID.Blood,
                    -Projectile.velocity.X * 0.08f, -Projectile.velocity.Y * 0.08f, 120, default, 1f);
                dust.noGravity = true;
            }
            return;
        }

        int npcIndex = (int)Projectile.ai[0];
        if (npcIndex < 0 || npcIndex >= Main.maxNPCs)
        {
            StartRetract();
            return;
        }

        NPC npc = Main.npc[npcIndex];
        if (!npc.active || npc.life <= 0 || !CanHook(npc))
        {
            StartRetract();
            return;
        }

        // 钩住后常驻：钉在被钩目标身上，不再吃碰撞
        Projectile.timeLeft = 2;
        Projectile.tileCollide = false;
        Projectile.friendly = false;
        Projectile.velocity = Vector2.Zero;
        Projectile.Center = npc.Center;

        float breakRange = BitterWhipPlayer.GetWhipRangePixels(owner) * 1.4f + 64f;
        if (Vector2.DistanceSquared(npc.Center, owner.Center) > breakRange * breakRange)
        {
            StartRetract();
            return;
        }

        if (Projectile.ai[1] == StateAttached)
        {
            // 钩住 6 秒还没甩，鞭子自动收回（带回收动画）
            if (++Projectile.frameCounter > AttachLifetimeFrames)
                StartRetract();
            return;
        }

        UpdateFling(owner, npc);
    }

    /// <summary>第二次右键触发：把钩住的目标往身后甩 200°。</summary>
    public void StartFling()
    {
        if (Projectile.ai[1] != StateAttached)
            return;

        int npcIndex = (int)Projectile.ai[0];
        if (npcIndex < 0 || npcIndex >= Main.maxNPCs)
            return;

        NPC npc = Main.npc[npcIndex];
        Player owner = Main.player[Projectile.owner];

        Vector2 offset = npc.Center - owner.Center;
        float startAngle = offset.ToRotation();
        Projectile.localAI[0] = startAngle;
        Projectile.localAI[1] = MathHelper.Clamp(offset.Length(), 48f, 240f);

        // 永远从头顶往身后甩（不往前/往下扫）：屏幕 Y 向下，负数角=逆时针=向上
        Projectile.ai[2] = -(owner.direction >= 0 ? 1f : -1f);

        Projectile.frameCounter = 0;
        Projectile.ai[1] = StateFlinging;
        Projectile.netUpdate = true;

        SoundEngine.PlaySound(SoundID.Item71 with { Volume = 0.7f, Pitch = -0.2f }, owner.Center);
    }

    private void UpdateFling(Player owner, NPC npc)
    {
        Projectile.frameCounter++;

        float progress = MathHelper.Clamp(Projectile.frameCounter / (float)FlingFrames, 0f, 1f);
        float eased = MathHelper.SmoothStep(0f, 1f, progress);

        float startAngle = Projectile.localAI[0];
        float radius = Projectile.localAI[1];
        float dir = Projectile.ai[2] >= 0f ? 1f : -1f;
        float angle = startAngle + dir * FlingSweep * eased;

        Vector2 target = owner.Center + angle.ToRotationVector2() * radius;

        if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            // 用 14×14 探针测墙：忽略脚下地面，只认真正挡住去路的实心块
            const int probe = 14;
            Vector2 halfProbe = new Vector2(probe * 0.5f);
            bool blocked = Collision.SolidCollision(target - halfProbe, probe, probe)
                || Collision.SolidCollision(Vector2.Lerp(npc.Center, target, 0.5f) - halfProbe, probe, probe);

            if (blocked)
            {
                SlamIntoWall(owner, npc, target - npc.Center);
                return;
            }

            npc.Center = target;
            npc.velocity = Vector2.Zero;
            npc.netUpdate = true;
        }

        if (progress >= 1f)
            ReleaseBehind(owner, npc);
    }

    /// <summary>甩动撞墙：提前脱手，固定 60 点伤害。</summary>
    private void SlamIntoWall(Player owner, NPC npc, Vector2 impactDirection)
    {
        Vector2 half = npc.Size * 0.5f;
        Vector2 spot = npc.Center;
        if (Collision.SolidCollision(spot - half, npc.width, npc.height))
        {
            // 已经卡进墙里就退回主人一侧，避免把敌人塞进地形
            npc.Center = Vector2.Lerp(owner.Center, npc.Center, 0.5f);
            npc.netUpdate = true;
        }

        int direction = npc.Center.X >= owner.Center.X ? 1 : -1;
        npc.velocity = new Vector2(-direction * 3f, -2.5f);
        npc.netUpdate = true;

        // 带刻印的目标撞墙：伤害翻倍（60 → 120），并消耗刻印
        WhipMarkGlobalNPC mark = npc.GetGlobalNPC<WhipMarkGlobalNPC>();
        bool marked = mark.Marked;
        mark.Clear();

        int damage = marked ? WallSlamDamage * 2 : WallSlamDamage;
        npc.SimpleStrikeNPC(damage, direction, false, 6f, DamageClass.Summon);

        BitterWhipFxSystem.SpawnSlamBurst(npc.Center, marked ? 1.3f : 1f, impactDirection);

        for (int i = 0; i < 18; i++)
        {
            Vector2 velocity = Main.rand.NextVector2Circular(5f, 5f);
            Dust dust = Dust.NewDustDirect(npc.Center, 1, 1, DustID.Blood,
                velocity.X, velocity.Y, 100, default, 1.35f);
            dust.noGravity = true;
        }

        SoundEngine.PlaySound(SoundID.NPCHit1 with { Volume = 0.8f, Pitch = -0.3f }, npc.Center);
        StartRetract();
    }

    /// <summary>甩到位：把目标往身后抛出去（绝不往身前抛）。</summary>
    private void ReleaseBehind(Player owner, NPC npc)
    {
        float facing = owner.direction >= 0 ? 1f : -1f;
        npc.velocity = new Vector2(-facing * 9f, -3.5f);
        npc.netUpdate = true;

        SoundEngine.PlaySound(SoundID.Item1 with { Volume = 0.5f, Pitch = 0.3f }, npc.Center);
        StartRetract();
    }

    /// <summary>开始收鞭动画：从当前位置一路缩回手里。</summary>
    public void StartRetract()
    {
        if (Projectile.ai[1] == StateRetracting)
            return;

        Projectile.localAI[0] = Projectile.Center.X;
        Projectile.localAI[1] = Projectile.Center.Y;
        Projectile.frameCounter = 0;
        Projectile.ai[1] = StateRetracting;
        Projectile.friendly = false;
        Projectile.tileCollide = false;
        Projectile.timeLeft = 2;
        Projectile.netUpdate = true;

        SoundEngine.PlaySound(SoundID.Item65 with { Volume = 0.45f, Pitch = 0.25f }, Projectile.Center);
    }

    /// <summary>收鞭过程：鞭梢带着一点回弹从钩点缩回手边，12 帧后消失。</summary>
    private void UpdateRetract(Player owner)
    {
        Projectile.timeLeft = 2;
        Projectile.friendly = false;
        Projectile.tileCollide = false;
        Projectile.velocity = Vector2.Zero;
        Projectile.frameCounter++;

        float progress = MathHelper.Clamp(Projectile.frameCounter / (float)RetractFrames, 0f, 1f);
        float eased = MathHelper.SmoothStep(0f, 1f, progress);

        Vector2 from = new Vector2(Projectile.localAI[0], Projectile.localAI[1]);
        Vector2 hand = owner.MountedCenter;
        Vector2 position = Vector2.Lerp(from, hand, eased);

        // 回弹：缩回去的半途往侧面甩一下，像鞭子被抽回来
        Vector2 normal = (from - hand).SafeNormalize(Vector2.UnitY).RotatedBy(MathHelper.PiOver2);
        position += normal * MathF.Sin(progress * MathHelper.Pi) * 14f * (1f - progress);

        Projectile.Center = position;

        if (progress >= 1f)
        {
            for (int i = 0; i < 6; i++)
            {
                Vector2 velocity = Main.rand.NextVector2Circular(2.5f, 2.5f);
                Dust dust = Dust.NewDustDirect(hand, 1, 1, DustID.Blood,
                    velocity.X, velocity.Y, 100, default, 1f);
                dust.noGravity = true;
            }

            Projectile.Kill();
        }
    }

    public override bool? CanHitNPC(NPC target)
    {
        if (Projectile.ai[1] != StateFlying)
            return false;
        return CanHook(target) ? null : false;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        // 固定 30 点：清掉来源缩放，走 Flat 不吃防御/减伤二次结算
        modifiers.SourceDamage *= 0f;
        modifiers.FinalDamage.Flat = HookDamage;
        modifiers.DisableCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (Projectile.ai[1] != StateFlying || !CanHook(target))
            return;

        Attach(target);
    }

    /// <summary>
    /// 高速钩子的扫掠判定：这一帧的位移线段如果穿过某个可钩目标的命中箱，
    /// 立刻钩住并停在原地（避免"跳格"穿过去、看起来还在继续走）。
    /// </summary>
    private bool TrySweepCatch(Player owner)
    {
        Vector2 from = Projectile.Center;
        Vector2 to = from + Projectile.velocity;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!CanHook(npc))
                continue;

            Rectangle box = npc.Hitbox;
            float point = 0f;
            if (!Collision.CheckAABBvLineCollision(box.TopLeft(), box.Size(), from, to, 14f, ref point))
                continue;

            int direction = npc.Center.X >= owner.Center.X ? 1 : -1;
            npc.SimpleStrikeNPC(HookDamage, direction, false, 0f, DamageClass.Summon);
            Attach(npc);
            return true;
        }

        return false;
    }

    /// <summary>钉到目标身上：立刻停住、清速度、进入常驻状态。</summary>
    private void Attach(NPC target)
    {
        Projectile.ai[0] = target.whoAmI;
        Projectile.ai[1] = StateAttached;
        Projectile.frameCounter = 0;
        Projectile.Center = target.Center;
        Projectile.velocity = Vector2.Zero;
        Projectile.timeLeft = 2;
        Projectile.tileCollide = false;
        Projectile.friendly = false;
        Projectile.netUpdate = true;

        for (int i = 0; i < 10; i++)
        {
            Vector2 velocity = Main.rand.NextVector2Circular(4f, 4f);
            Dust dust = Dust.NewDustDirect(target.Center, 1, 1, DustID.Blood,
                velocity.X, velocity.Y, 100, default, 1.2f);
            dust.noGravity = true;
        }

        SoundEngine.PlaySound(SoundID.Item156 with { Volume = 0.55f, Pitch = 0.1f }, target.Center);
    }

    /// <summary>能被钩的只有普通敌人：Boss / 事件 Boss / 无敌 / 不可伤害 / 友好 一律排除。</summary>
    public static bool CanHook(NPC npc)
    {
        if (!npc.active || npc.life <= 0)
            return false;
        if (npc.immortal || npc.dontTakeDamage || npc.friendly || npc.townNPC)
            return false;
        if (IsBossLike(npc))
            return false;
        return npc.CanBeChasedBy();
    }

    /// <summary>
    /// 判"Boss 级目标"（含事件 Boss，不只看 NPC.boss）：
    /// <list type="bullet">
    /// <item><c>npc.boss</c> / <see cref="NPCID.Sets.ShouldBeCountedAsBoss"/>（原版里那几个 boss=false 的，如天界柱）；</item>
    /// <item>Bestiary 的 Boss 排序表（<see cref="NPCID.Sets.BossBestiaryPriority"/>）——事件 Boss 大多只在这里，
    /// 如哀木、常绿尖叫怪、圣诞坦克、冰雪女王、荷兰飞盗船、火星飞碟、黑暗魔法师/食人魔/双足翼龙；</item>
    /// <item><c>npc.BossBar</c>（模组 Boss 自定义血条）；</item>
    /// <item>多体节 Boss 的任意体节：顺着 <c>realLife</c> 看头，是 Boss 就整条都算。</item>
    /// </list>
    /// </summary>
    public static bool IsBossLike(NPC npc)
    {
        if (npc.boss || NPCID.Sets.ShouldBeCountedAsBoss[npc.type])
            return true;

        if (npc.BossBar != null)
            return true;

        if (NPCID.Sets.BossBestiaryPriority != null
            && NPCID.Sets.BossBestiaryPriority.Contains(npc.type))
            return true;

        int head = npc.realLife;
        if (head >= 0 && head < Main.maxNPCs && head != npc.whoAmI)
        {
            NPC parent = Main.npc[head];
            if (parent.active
                && (parent.boss || NPCID.Sets.ShouldBeCountedAsBoss[parent.type]))
                return true;
        }

        return false;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active)
            return false;

        // 出钩阶段就画我们自己的鞭子：鞭身从手里掠出去咬住钩点；
        // 钩住之后继续连着敌人，全程只有这一套动画。
        List<Vector2> points = new List<Vector2>();
        bool flying = Projectile.ai[1] == StateFlying;
        BitterWhipDraw.BuildTetherPoints(points, owner.MountedCenter, Projectile.Center, 26,
            flying ? 0f : 1f);

        Color body = Lighting.GetColor(Projectile.Center.ToTileCoordinates(), Color.White);
        BitterWhipDraw.Draw(points, body, Color.White, 1.2f, owner.direction == 1);

        return false;
    }
}
