using System;
using System.Collections.Generic;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.NightmaresNucleus;

/// <summary>
/// 梦魇核心 V2 · 幻痛延迟（新案被动）：储存受到的攻击，17 帧后才真正生效。
/// <para>
/// 做法：命中当帧把被扣掉的血补回去并记进队列，17 帧后用 <see cref="NPC.StrikeNPC(NPC.HitInfo, bool, bool)"/>
/// 直接结算（伤害已经过一次防御/暴击计算，这里不再重算）。致死一击也一并推迟——
/// <see cref="CheckDead"/> 在队列非空时先压住死亡流程。
/// </para>
/// </summary>
public partial class NightmaresNucleus
{
    private const int DamageDelayTicks = 17;
    private const int MaxPendingHits = 64;

    private readonly List<PendingHit> _pendingHits = new();
    private bool _applyingDelayedDamage;

    private struct PendingHit
    {
        public int Damage;
        public int TicksLeft;
        public int Direction;
    }

    internal bool HasPendingDelayedDamage => _pendingHits.Count > 0;

    public override void ModifyIncomingHit(ref NPC.HitModifiers modifiers)
    {
        // 真延迟：命中当帧不弹伤害数字，等 17f 后结算时再弹
        modifiers.HideCombatText();
    }

    private void QueueDelayedHit(int damage, int direction)
    {
        if (damage <= 0 || !NPC.active)
            return;

        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        // 先立刻把血补回去：真正扣血留到 17f 后
        // 已经进入死亡演出/最终死亡后，后续命中不再回血/排队，避免逆转死亡状态。
        if (_deathSequenceStarted && !_allowFinalDeath)
            return;

        // 命中当帧先把被扣掉的血补回去，17f 后再统一结算伤害
        NPC.life = (int)Math.Min((long)NPC.lifeMax, (long)NPC.life + damage);

        // 队列满了就把最老的一笔立刻结算，避免伤害凭空蒸发
        while (_pendingHits.Count >= MaxPendingHits)
        {
            ApplyDelayedHit(_pendingHits[0]);
            _pendingHits.RemoveAt(0);
        }

        _pendingHits.Add(new PendingHit
        {
            Damage = damage,
            TicksLeft = DamageDelayTicks,
            Direction = direction == 0 ? 1 : direction
        });
    }

    private void UpdateDelayedDamage()
    {
        if (_pendingHits.Count == 0)
            return;

        for (int i = _pendingHits.Count - 1; i >= 0; i--)
        {
            PendingHit hit = _pendingHits[i];
            hit.TicksLeft--;
            if (hit.TicksLeft > 0)
            {
                _pendingHits[i] = hit;
                continue;
            }

            // 无敌窗口（接力激光隐没等）里先压着，等能打了再结算
            if (NPC.dontTakeDamage && !_deathSequenceStarted)
            {
                hit.TicksLeft = 1;
                _pendingHits[i] = hit;
                continue;
            }

            _pendingHits.RemoveAt(i);
            ApplyDelayedHit(hit);

            if (_deathSequenceStarted && !_allowFinalDeath)
            {
                _pendingHits.Clear();
                return;
            }
        }
    }

    private void ApplyDelayedHit(PendingHit hit)
    {
        if (!NPC.active || NPC.dontTakeDamage)
            return;

        if (_deathSequenceStarted && !_allowFinalDeath)
            return;

        var info = new NPC.HitInfo
        {
            Damage = hit.Damage,
            SourceDamage = hit.Damage,
            HitDirection = hit.Direction
        };

        _applyingDelayedDamage = true;
        try
        {
            NPC.StrikeNPC(info, fromNet: false, noPlayerInteraction: true);
        }
        finally
        {
            _applyingDelayedDamage = false;
        }
    }

    /// <summary>
    /// 虚影把伤害转给本体：走正常 StrikeNPC 路径但不在玩家命中钩子里，所以当场结算；
    /// 用 _applyingDelayedDamage 绕过 CheckDead 的“等待延迟伤害”分支，保证致死时也能正常进入死亡演出。
    /// </summary>
    internal void ApplyPhantomTransferDamage(int damage, int hitDirection = 0)
    {
        if (damage <= 0 || !NPC.active || NPC.dontTakeDamage)
            return;

        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        if (_deathSequenceStarted && !_allowFinalDeath)
            return;

        var info = new NPC.HitInfo
        {
            Damage = damage,
            SourceDamage = damage,
            HitDirection = hitDirection
        };

        bool wasApplying = _applyingDelayedDamage;
        _applyingDelayedDamage = true;
        try
        {
            NPC.StrikeNPC(info, fromNet: false, noPlayerInteraction: true);
        }
        finally
        {
            _applyingDelayedDamage = wasApplying;
        }
    }
}
