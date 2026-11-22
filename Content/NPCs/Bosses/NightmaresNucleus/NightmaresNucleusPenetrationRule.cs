using System;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;
using Luxcinder.Content.NPCs.Bosses.NightmaresNucleus.LinkedEntities;

namespace Luxcinder.Content.NPCs.Bosses.NightmaresNucleus;

/// <summary>
/// 恍惚之握被动 · 穿透衰减（V2 设计案）：
/// 同一颗弹幕在 15f 内先后命中本体与恍惚之握时，每多命中一个**不同目标**，伤害再乘 0.5。
/// 本体 + 2 只恍惚之握 = 0.5 × 0.5 = 25%。
/// <para>
/// 记忆挂在弹幕实体上（<see cref="InstancePerEntity"/>），只记 3 个槽位（本体 + 2 握），
/// 结构体字段按值拷贝，避免全局实例克隆时共享引用。
/// </para>
/// </summary>
public sealed class NightmaresNucleusPenetrationRule : GlobalProjectile
{
    private const uint WindowTicks = 15;
    private const int SlotCount = 3;

    private struct HitMemory
    {
        public int TargetId;
        public uint Tick;
        public bool IsBoss;
    }

    private HitMemory _slot0;
    private HitMemory _slot1;
    private HitMemory _slot2;

    public override bool InstancePerEntity => true;

    public override void OnSpawn(Projectile projectile, IEntitySource source)
    {
        _slot0 = _slot1 = _slot2 = new HitMemory { TargetId = -1 };
    }

    public override void ModifyHitNPC(Projectile projectile, NPC target, ref NPC.HitModifiers modifiers)
    {
        if (!IsLinkedTarget(target))
            return;

        uint now = Main.GameUpdateCount;
        bool currentIsBoss = IsBoss(target);

        Span<HitMemory> memory = stackalloc HitMemory[SlotCount];
        memory[0] = _slot0;
        memory[1] = _slot1;
        memory[2] = _slot2;

        bool alreadyRecorded = false;
        int otherTargets = 0;
        bool memoryHasBoss = false;
        bool memoryHasGrasp = false;

        for (int i = 0; i < memory.Length; i++)
        {
            if (memory[i].TargetId < 0 || now - memory[i].Tick > WindowTicks)
            {
                memory[i] = new HitMemory { TargetId = -1 };
                continue;
            }

            if (memory[i].TargetId == target.whoAmI)
                alreadyRecorded = true;
            else
                otherTargets++;

            if (memory[i].IsBoss)
                memoryHasBoss = true;
            else
                memoryHasGrasp = true;
        }

        if (!alreadyRecorded)
        {
            // 必须「本体 + 恍惚之握」同时在场才衰减：只打两只握、不碰本体不触发
            bool pairHasBoss = memoryHasBoss || currentIsBoss;
            bool pairHasGrasp = memoryHasGrasp || !currentIsBoss;

            if (pairHasBoss && pairHasGrasp)
            {
                // 窗口内每多命中一个不同目标就再乘 0.5（本体 + 2 握 = 25%）
                int halvings = Math.Min(otherTargets, SlotCount - 1);
                for (int i = 0; i < halvings; i++)
                    modifiers.FinalDamage *= 0.5f;
            }

            RecordHit(memory, target.whoAmI, currentIsBoss, now);
        }
        else
        {
            // 同一目标重复命中：只刷新时间戳，不叠乘
            for (int i = 0; i < memory.Length; i++)
            {
                if (memory[i].TargetId == target.whoAmI)
                {
                    memory[i].Tick = now;
                    break;
                }
            }
        }

        _slot0 = memory[0];
        _slot1 = memory[1];
        _slot2 = memory[2];
    }

    /// <summary>把本次命中写进空槽；没有空槽就顶掉最老的一条。</summary>
    private static void RecordHit(Span<HitMemory> memory, int targetId, bool isBoss, uint now)
    {
        int oldest = 0;
        for (int i = 0; i < memory.Length; i++)
        {
            if (memory[i].TargetId < 0)
            {
                memory[i] = new HitMemory { TargetId = targetId, Tick = now, IsBoss = isBoss };
                return;
            }

            if (memory[i].Tick < memory[oldest].Tick)
                oldest = i;
        }

        memory[oldest] = new HitMemory { TargetId = targetId, Tick = now, IsBoss = isBoss };
    }

    private static bool IsBoss(NPC target) => target.type == ModContent.NPCType<NightmaresNucleus>();

    private static bool IsLinkedTarget(NPC target)
    {
        if (target is null || !target.active)
            return false;

        int type = target.type;
        return type == ModContent.NPCType<NightmaresNucleus>()
            || type == ModContent.NPCType<NucleusDazedGrasp>();
    }
}
