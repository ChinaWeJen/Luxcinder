using System;
using Luxcinder.Content.Items.BOSS_Booty.NightmareCore;
using Luxcinder.Content.Projectiles.NightmareCore;
using Luxcinder.Content.Projectiles.NightmareCore.Weapon;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Players;

/// <summary>
/// 苦恨鞭子的右键血钩（2026-11-21，DxP）：
/// 右键出钩（没钩中前不会再出第二根），钩住后再右键把目标甩到身后 200°。
/// 这里只做输入路由与冷却，钩子本身的状态在 <see cref="BitterHook"/> 里。
/// </summary>
public sealed class BitterWhipPlayer : ModPlayer
{
    private const int HookCooldownFrames = 24;
    private const int FlingCooldownFrames = 12;
    // 2026-12-12 DxP：右键血钩射速翻倍（18 → 36）
    private const float HookSpeed = 36f;

    /// <summary>一次二连鞭打完的收势冷却（0.5 秒）。</summary>
    public const int ComboCooldownFrames = 30;

    private bool _wasRightDown;
    private int _cooldown;
    private int _lastItemAnimation;

    /// <summary>二连鞭后的收势剩余帧数，&gt;0 时不能再次起鞭。</summary>
    public int ComboCooldown;

    public override void PostUpdate()
    {
        if (_cooldown > 0)
            _cooldown--;
        if (ComboCooldown > 0)
            ComboCooldown--;

        UpdateDoubleLash();
        ApplyTetherLeash();
    }

    /// <summary>
    /// 左键二连鞭：第一次鞭击由物品自己 Shoot 出来，手臂动画过半时补第二道；
    /// 补完进 0.5 秒收势冷却，免得看起来像全自动鞭打。
    /// </summary>
    private void UpdateDoubleLash()
    {
        int animation = Player.itemAnimation;
        int max = Player.itemAnimationMax;

        if (Player.whoAmI == Main.myPlayer && Player.HeldItem.ModItem is Bitter
            && Player.altFunctionUse != 2 && max > 0 && animation > 0)
        {
            int half = max / 2;
            if (_lastItemAnimation > half && animation <= half)
            {
                SpawnWhipLash(canMark: true);
                ComboCooldown = ComboCooldownFrames;
            }
        }

        _lastItemAnimation = animation;
    }

    /// <summary>甩出一道原版鞭击：速度大小必须跟原版 Shoot 一致（长度吃 velocity.Length()）。</summary>
    private int SpawnWhipLash(bool canMark)
    {
        if (Player.whoAmI != Main.myPlayer || Player.dead)
            return -1;

        Item item = Player.HeldItem;
        float facing = Player.direction == 0 ? 1f : Player.direction;
        Vector2 aim = (Main.MouseWorld - Player.MountedCenter)
            .SafeNormalize(Vector2.UnitX * facing);

        int index = Projectile.NewProjectile(Player.GetSource_ItemUse(item), Player.MountedCenter,
            aim * item.shootSpeed, ModContent.ProjectileType<BitterProjectile>(),
            item.damage, item.knockBack, Player.whoAmI);

        // ai[1] = 1 表示"这道鞭不留刻印"（右键甩出的鞭用）
        if (!canMark && index >= 0 && index < Main.maxProjectiles)
            Main.projectile[index].ai[1] = 1f;

        return index;
    }

    /// <summary>
    /// 钩住期间玩家被"鞭长"拴住：离被钩敌人不能超过鞭子最大鞭打距离（30 格）。
    /// 只夹玩家、不动敌人——敌人跑远就把玩家拽过去，像真被鞭子牵着。
    /// </summary>
    private void ApplyTetherLeash()
    {
        if (Player.whoAmI != Main.myPlayer || Player.dead)
            return;

        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile projectile = Main.projectile[i];
            if (!projectile.active || projectile.owner != Player.whoAmI
                || projectile.type != ModContent.ProjectileType<BitterHook>())
                continue;
            if (projectile.ai[1] != BitterHook.StateAttached)
                continue;

            int npcIndex = (int)projectile.ai[0];
            if (npcIndex < 0 || npcIndex >= Main.maxNPCs)
                return;

            NPC npc = Main.npc[npcIndex];
            if (!npc.active || npc.life <= 0)
                return;

            Vector2 offset = Player.Center - npc.Center;
            float distance = offset.Length();
            float range = GetWhipRangePixels(Player);
            if (distance <= range)
                return;

            Vector2 direction = offset / distance;
            Player.Center = npc.Center + direction * range;

            // 只抹掉往外扯的速度，切向移动保留（还能绕着敌人走）
            float outward = Vector2.Dot(Player.velocity, direction);
            if (outward > 0f)
                Player.velocity -= direction * outward;

            return;
        }
    }

    public override void ProcessTriggers(TriggersSet triggersSet)
    {
        if (Player.whoAmI != Main.myPlayer || Main.gameMenu)
            return;

        bool down = !Player.dead && !Player.mouseInterface
            && Player.HeldItem.ModItem is Bitter && Main.mouseRight;

        if (!down)
        {
            _wasRightDown = false;
            return;
        }

        if (_wasRightDown)
            return;

        _wasRightDown = true;

        // 出钩交给物品的 alt-use（这样手臂/鞭子动画才会正常播）；
        // 这里只负责"已经钩住时再按一次 → 甩"。
        if (_cooldown > 0)
            return;

        int attached = FindHook(BitterHook.StateAttached);
        if (attached >= 0 && Main.projectile[attached].ModProjectile is BitterHook hook)
        {
            hook.StartFling();
            _cooldown = FlingCooldownFrames;
        }
    }

    /// <summary>
    /// 当前持有鞭子的理论最大鞭打距离（像素），与原版 FillWhipControlPoints 同源：
    /// velocity.Length() × 基础使用时长×2 × whipRangeMultiplier × RangeMultiplier。
    /// </summary>
    public static float GetWhipRangePixels(Player player)
    {
        Item item = player.HeldItem;
        if (item.ModItem is not Bitter)
            return BitterHook.TetherMaxPixels;

        int useAnimation = ContentSamples.ItemsByType[item.type].useAnimation;
        const float rangeMultiplier = 1.5f; // 与 BitterProjectile.WhipSettings.RangeMultiplier 保持一致
        return item.shootSpeed * useAnimation * 2f * player.whipRangeMultiplier * rangeMultiplier;
    }

    /// <summary>右键能否起手出钩——给 <see cref="Bitter.CanUseItem"/> 用。</summary>
    public bool HookReady => _cooldown <= 0
        && FindHook(BitterHook.StateAttached) < 0
        && FindHook(BitterHook.StateFlying) < 0;

    /// <summary>
    /// 钩子已经咬住敌人（含正在甩动）：这期间鞭子必须双手拽着，左键鞭打一律封掉
    /// （2026-11-22 DxP 要求）。
    /// </summary>
    public bool HookedOntoEnemy => FindHook(BitterHook.StateAttached) >= 0
        || FindHook(BitterHook.StateFlinging) >= 0;

    /// <summary>物品 alt-use（右键）真正甩出去：只走我们自己的鞭子动画 + 血钩。</summary>
    public void ThrowHook()
    {
        float facing = Player.direction == 0 ? 1f : Player.direction;
        Vector2 aim = (Main.MouseWorld - Player.MountedCenter)
            .SafeNormalize(Vector2.UnitX * facing);

        // 继承玩家速度：高速移动时钩子不会被自己甩在身后（否则鞭打命中、钩子却追不上）
        Vector2 throwVelocity = aim * HookSpeed + Player.velocity;
        if (throwVelocity.Length() > 64f)
            throwVelocity = throwVelocity.SafeNormalize(aim) * 64f;

        int index = Projectile.NewProjectile(Player.GetSource_ItemUse(Player.HeldItem),
            Player.MountedCenter, throwVelocity, ModContent.ProjectileType<BitterHook>(),
            BitterHook.HookDamage, 0f, Player.whoAmI);

        if (index >= 0 && index < Main.maxProjectiles)
        {
            // 飞行时间按"鞭长 + 余量"和实际出手速度算，别让钩子没飞到极限距离就自己消失
            float range = GetWhipRangePixels(Player) + 32f;
            float speed = MathF.Max(HookSpeed * 0.5f, throwVelocity.Length());
            Main.projectile[index].netUpdate = true;
            Main.projectile[index].timeLeft = (int)MathF.Ceiling(range / speed) + 10;
        }

        _cooldown = HookCooldownFrames;
        SoundEngine.PlaySound(SoundID.Item1 with { Volume = 0.45f, Pitch = 0.2f }, Player.Center);
    }

    private int FindHook(int state)
    {
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile projectile = Main.projectile[i];
            if (projectile.active && projectile.owner == Player.whoAmI
                && projectile.type == ModContent.ProjectileType<BitterHook>()
                && projectile.ai[1] == state)
                return i;
        }

        return -1;
    }
}
