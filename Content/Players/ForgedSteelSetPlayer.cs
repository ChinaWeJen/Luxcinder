using Luxcinder.Content.Effects;
using Luxcinder.Content.Achievements;
using Luxcinder.Content.Items.ForgedSteelSeries.Armor;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Players;

/// <summary>
/// 泽铁护甲套装奖励（2026-11-22，DxP）：
/// 按套装奖励键（默认 C）向前冲锋 3 秒，速度 15 格/秒；
/// 冲锋期间锁死 WASD、不能改变方向，但可以空格跳；
/// 撞到物块或敌人立刻停下，对撞到的敌人造成 50 点伤害；冷却 30 秒。
/// </summary>
public sealed class ForgedSteelSetPlayer : ModPlayer
{
    /// <summary>冲锋持续时间（3 秒）。</summary>
    public const int DashDurationFrames = 180;

    /// <summary>冲锋速度：30 格/秒 → 8 px/帧（60 帧 = 1 秒，1 格 = 16 px）。</summary>
    public const float DashSpeed = 30f * 16f / 60f;

    public const int DashDamage = 50;
    public const int CooldownFrames = 1800; // 30 秒

    public int DashTimeLeft;
    public int Cooldown;

    /// <summary>前倾视觉量（0~1）：冲刺时快速压下去，结束后慢慢回正，避免瞬间弹回。</summary>
    public float LeanVisual;

    private int _dashDir = 1;
    private float _lastX;
    private int _dustTimer;

    public bool Dashing => DashTimeLeft > 0;

    private bool WearingFullSet()
        => Player.armor[0].type == ModContent.ItemType<ForgedSteelHead>()
        && Player.armor[1].type == ModContent.ItemType<ForgedSteelBody>()
        && Player.armor[2].type == ModContent.ItemType<ForgedSteelLegs>();

    public override void ProcessTriggers(TriggersSet triggersSet)
    {
        if (Player.whoAmI != Main.myPlayer || Main.gameMenu)
            return;

        if (Luxcinder.ArmorSetBonusKeybind?.JustPressed == true)
            TryStartDash();
    }

    private void TryStartDash()
    {
        if (!Player.active || Player.dead || Player.CCed || Dashing || Cooldown > 0)
            return;
        if (Player.mount.Active || !WearingFullSet())
            return;

        _dashDir = Player.direction == 0 ? 1 : Player.direction;
        DashTimeLeft = DashDurationFrames;
        Cooldown = CooldownFrames; // 冷却从起跑就开始算
        _dustTimer = 0;
        _lastX = Player.position.X;

        Player.velocity.X = _dashDir * DashSpeed;

        SoundEngine.PlaySound(SoundID.Item1 with { Volume = 0.7f, Pitch = -0.35f }, Player.Center);

        for (int i = 0; i < 12; i++)
        {
            Vector2 velocity = new Vector2(-_dashDir * Main.rand.NextFloat(1.5f, 4f),
                -Main.rand.NextFloat(0.5f, 2.5f));
            Dust dust = Dust.NewDustPerfect(Player.Bottom - new Vector2(_dashDir * 8f, 0f),
                DustID.Iron, velocity, 0, default, 1.15f);
            dust.noGravity = true;
        }
    }

    public override void PreUpdateMovement()
    {
        if (!Dashing)
            return;

        // 不能 WASD：四个方向输入全关（空格跳跃 controlJump 不动，照常可跳）
        Player.controlLeft = false;
        Player.controlRight = false;
        Player.controlUp = false;
        Player.controlDown = false;

        // 不能改变方向：每帧把水平速度钉死，惯性 / 击退都带不偏；
        // 朝向也钉死，否则按反方向键会让精灵转身，看着像"背朝前倒着冲"
        Player.direction = _dashDir;
        Player.velocity.X = _dashDir * DashSpeed;
    }

    public override void PostUpdate()
    {
        LeanVisual = MathHelper.Lerp(LeanVisual, Dashing ? 1f : 0f, 0.2f);
        if (LeanVisual < 0.001f)
            LeanVisual = 0f;

        if (Cooldown > 0)
            Cooldown--;

        if (!Dashing)
            return;

        if (Player.dead)
        {
            EndDash();
            return;
        }

        // 半路脱掉套装（或骑上坐骑）就中断冲锋
        if (Player.mount.Active || !WearingFullSet())
        {
            EndDash();
            return;
        }

        // 移动阶段可能又按输入翻了朝向，这里再钉一次，保证永远是朝冲刺方向
        Player.direction = _dashDir;

        // 手部改成"顶盾冲锋"姿势（不是跑步摆臂）
        ApplyDashPose();

        // 撞到敌人：造成 50 点伤害、立刻停下，并把玩家反弹回去
        if (TryHitEnemy(out Vector2 enemyPoint))
        {
            EndDash(enemyPoint, hitEnemy: true);
            BounceBack();
            return;
        }

        // 撞到物块：位置几乎没推进、水平速度也被地形吃掉 → 停下
        float moved = Math.Abs(Player.position.X - _lastX);
        _lastX = Player.position.X;
        if (moved < DashSpeed * 0.4f && Math.Abs(Player.velocity.X) < DashSpeed * 0.4f)
        {
            EndDash(Player.Center, hitEnemy: false);
            return;
        }

        DashTimeLeft--;
        if (DashTimeLeft <= 0)
        {
            EndDash();
            return;
        }

        SpawnDashDust();
    }

    public override void TransformDrawData(ref PlayerDrawSet drawInfo)
    {
        if (drawInfo.drawPlayer != Player || LeanVisual <= 0.001f)
            return;

        // 身体向前压 10°（绕脚底转），头只跟 1/4 角度，看起来是"顶出去"而不是整个人栽倒
        float direction = Player.direction == 0 ? 1f : Player.direction;
        float lean = MathHelper.ToRadians(10f) * LeanVisual * direction;

        Vector2 pivot = Player.Bottom + new Vector2(0f, Player.gfxOffY) - Main.screenPosition;
        var cache = drawInfo.DrawDataCache;

        for (int i = 0; i < cache.Count; i++)
        {
            DrawData data = cache[i];
            data.position = pivot + (data.position - pivot).RotatedBy(lean);

            bool isHead = data.origin == drawInfo.headVect;
            data.rotation += isHead ? lean * 0.25f : lean;

            cache[i] = data;
        }
    }

    /// <summary>冲锋姿势：双手不收在身侧，而是向前顶出去（前臂全伸、后臂半伸偏低），带一点用力抖动。</summary>
    private void ApplyDashPose()
    {
        float forward = _dashDir > 0f ? -MathHelper.PiOver2 : MathHelper.PiOver2;
        float pump = MathF.Sin(Main.GlobalTimeWrappedHourly * 16f) * 0.07f;

        Player.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full,
            forward + 0.18f * _dashDir + pump);
        Player.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters,
            forward + 0.62f * _dashDir - pump);
    }

    /// <summary>撞到敌人后的反弹：人往回弹一段（带一点上抛），像撞到硬物被顶回来。</summary>
    private void BounceBack()
    {
        Player.velocity.X = -_dashDir * 6f;
        Player.velocity.Y = -3.6f;

        // 被弹回来的烟：脚下往后拖一道
        for (int i = 0; i < 10; i++)
        {
            Vector2 velocity = new(-_dashDir * Main.rand.NextFloat(0.6f, 2.4f),
                -Main.rand.NextFloat(0.2f, 1.8f));
            Dust dust = Dust.NewDustPerfect(Player.Bottom - new Vector2(_dashDir * 6f, 0f),
                DustID.Iron, velocity, 0, default, 1.1f);
            dust.noGravity = true;
        }
    }

    private bool TryHitEnemy(out Vector2 hitPoint)
    {
        hitPoint = default;

        Rectangle body = Player.Hitbox;
        Rectangle probe = new(_dashDir > 0 ? body.Right - 4 : body.X - 28,
            body.Y - 4, 32, body.Height + 8);

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active || npc.life <= 0 || npc.friendly || npc.townNPC)
                continue;
            if (npc.dontTakeDamage || npc.immortal || !npc.CanBeChasedBy())
                continue;
            if (!npc.Hitbox.Intersects(probe))
                continue;

            hitPoint = npc.Center;

            if (Player.whoAmI == Main.myPlayer &&
                npc.SimpleStrikeNPC(DashDamage, _dashDir, false, 4f, DamageClass.Melee) > 0)
                LuxAchievementProgress.Grant(Player, AchievementEvent.SteelCharge);

            return true;
        }

        return false;
    }

    private void SpawnDashDust()
    {
        if (++_dustTimer < 2)
            return;
        _dustTimer = 0;

        Vector2 position = Player.Bottom - new Vector2(_dashDir * 10f, 0f)
            + new Vector2(0f, -Main.rand.NextFloat(2f, 14f));
        Dust dust = Dust.NewDustPerfect(position, DustID.Iron,
            new Vector2(-_dashDir * Main.rand.NextFloat(2f, 5f), -Main.rand.NextFloat(0.6f, 2.4f)),
            0, default, 1.15f);
        dust.noGravity = true;

        if (Main.rand.NextBool(3))
        {
            Dust smoke = Dust.NewDustPerfect(Player.Center - new Vector2(_dashDir * 18f, 0f),
                DustID.Smoke, new Vector2(-_dashDir * 1.4f, -0.6f), 120, default, 0.95f);
            smoke.noGravity = true;
        }
    }

    private void EndDash(Vector2? impactPoint = null, bool hitEnemy = false)
    {
        DashTimeLeft = 0;
        Player.velocity.X *= 0.35f;

        // 收势：放开复合手臂，回到原版动画（不放开会残留"一直举手"）
        Player.SetCompositeArmFront(false, Player.CompositeArmStretchAmount.None, 0f);
        Player.SetCompositeArmBack(false, Player.CompositeArmStretchAmount.None, 0f);

        if (impactPoint is not Vector2 point)
            return;

        SoundEngine.PlaySound((hitEnemy ? SoundID.NPCHit4 : SoundID.Tink)
            with { Volume = 0.85f, Pitch = -0.25f }, point);

        for (int i = 0; i < 14; i++)
        {
            Vector2 velocity = new(Main.rand.NextFloat(-3f, 3f), -Main.rand.NextFloat(0.5f, 3.5f));
            Dust dust = Dust.NewDustPerfect(point + Main.rand.NextVector2Circular(10f, 10f),
                Main.rand.NextBool(3) ? DustID.Smoke : DustID.Iron, velocity, 0, default,
                Main.rand.NextFloat(1f, 1.5f));
            dust.noGravity = true;
        }

        ScreenShakeSystem.ShakeAt(point, 5f, 900f);
    }
}
