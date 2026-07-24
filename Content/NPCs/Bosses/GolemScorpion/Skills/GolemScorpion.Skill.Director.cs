using Luxcinder.Content.NPCs.Core.BossPhysics;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.GolemScorpion;

public partial class GolemScorpion : ModNPC
{
    private static readonly ScheduledAttack[] AttackPatternOpening =
    {
        ScheduledAttack.Charge,
        ScheduledAttack.DashLeap,
    };

    private static readonly ScheduledAttack[] AttackPatternBurrow =
    {
        ScheduledAttack.BurrowStrike,
        ScheduledAttack.Charge,
        ScheduledAttack.DashLeap,
    };

    private static readonly ScheduledAttack[] AttackPatternBoulder =
    {
        ScheduledAttack.GiantBoulder,
        ScheduledAttack.MountainScoop,
        ScheduledAttack.Charge,
        ScheduledAttack.DashLeap,
        ScheduledAttack.BurrowStrike,
    };

    private static readonly ScheduledAttack[] AttackPatternArc =
    {
        ScheduledAttack.LongArcDash,
        ScheduledAttack.MountainScoop,
        ScheduledAttack.Charge,
        ScheduledAttack.DashLeap,
        ScheduledAttack.BurrowStrike,
        ScheduledAttack.GiantBoulder,
    };

    private static readonly ScheduledAttack[] AttackPatternShatter =
    {
        ScheduledAttack.SkyShatter,
        ScheduledAttack.MountainScoop,
        ScheduledAttack.Charge,
        ScheduledAttack.DashLeap,
        ScheduledAttack.BurrowStrike,
        ScheduledAttack.LongArcDash,
        ScheduledAttack.GiantBoulder,
    };

    private static readonly ScheduledAttack[] AttackPatternExecution =
    {
        ScheduledAttack.HeavySmash,
        ScheduledAttack.MountainScoop,
        ScheduledAttack.Charge,
        ScheduledAttack.DashLeap,
        ScheduledAttack.SkyShatter,
        ScheduledAttack.BurrowStrike,
        ScheduledAttack.LongArcDash,
        ScheduledAttack.GiantBoulder,
    };

    private int GetAttackPatternPhase()
    {
        float lifeRatio = GetLifeRatio();
        if (lifeRatio <= HeavySmashTriggerLifeRatio)
            return 5;
        if (lifeRatio <= SkyShatterTriggerLifeRatio)
            return 4;
        if (lifeRatio <= LongArcDashTriggerLifeRatio)
            return 3;
        if (lifeRatio <= GiantBoulderTriggerLifeRatio)
            return 2;
        if (lifeRatio <= BurrowStrikeTriggerLifeRatio)
            return 1;
        return 0;
    }

    private ScheduledAttack[] GetAttackPattern(int phase)
        => phase switch
        {
            1 => AttackPatternBurrow,
            2 => AttackPatternBoulder,
            3 => AttackPatternArc,
            4 => AttackPatternShatter,
            5 => AttackPatternExecution,
            _ => AttackPatternOpening,
        };

    private bool RunAttackDirector(Player target, float distance, in BossFlightProfile idleMotion)
    {
        if (target == null || !target.active || target.dead)
            return false;

        if (Main.netMode != NetmodeID.MultiplayerClient && AttackCooldown <= 0f)
        {
            if (TryStartScheduledAttack(target, distance))
                return true;
        }

        UpdateDirectorMovement(target, distance, idleMotion);
        return true;
    }

    private bool TryStartScheduledAttack(Player target, float distance)
    {
        int phase = GetAttackPatternPhase();
        if (_attackPatternPhase != phase)
        {
            _attackPatternPhase = phase;
            _attackPatternIndex = 0;
            NPC.netUpdate = true;
        }

        ScheduledAttack[] pattern = GetAttackPattern(phase);
        if (pattern.Length == 0)
            return false;

        int start = ((_attackPatternIndex % pattern.Length) + pattern.Length) % pattern.Length;
        for (int offset = 0; offset < pattern.Length; offset++)
        {
            int slot = (start + offset) % pattern.Length;
            ScheduledAttack attack = pattern[slot];
            if (!CanStartScheduledAttack(attack, distance))
                continue;

            AIState before = CurrentState;
            switch (attack)
            {
                case ScheduledAttack.Charge:
                    StartChargeWindup(target);
                    break;
                case ScheduledAttack.DashLeap:
                    StartDashLeap(target);
                    break;
                case ScheduledAttack.BurrowStrike:
                    StartBurrowStrike(target);
                    break;
                case ScheduledAttack.GiantBoulder:
                    StartGiantBoulderImpact(target);
                    break;
                case ScheduledAttack.SkyShatter:
                    StartSkyShatter(target);
                    break;
                case ScheduledAttack.LongArcDash:
                    StartLongArcDash(target);
                    break;
                case ScheduledAttack.HeavySmash:
                    StartHeavySmash(target);
                    break;
                case ScheduledAttack.MountainScoop:
                    StartMountainScoop(target);
                    break;
            }

            if (CurrentState == before)
                continue;

            _attackPatternIndex = (slot + 1) % pattern.Length;
            NPC.netUpdate = true;
            return true;
        }

        return false;
    }

    private bool CanStartScheduledAttack(ScheduledAttack attack, float distance)
    {
        return attack switch
        {
            ScheduledAttack.Charge => distance <= ChargeStartRange,
            ScheduledAttack.DashLeap =>
                _dashLeapCooldown <= 0 &&
                distance >= DashLeapTriggerMinRange &&
                distance <= DashLeapTriggerMaxRange,
            ScheduledAttack.BurrowStrike =>
                IsBurrowStrikeEnabled() &&
                _burrowStrikeCooldown <= 0,
            ScheduledAttack.GiantBoulder =>
                IsGiantBoulderImpactEnabled() &&
                _giantBoulderCooldown <= 0 &&
                distance >= GiantBoulderMinRange &&
                distance <= GiantBoulderMaxRange,
            ScheduledAttack.SkyShatter =>
                IsSkyShatterEnabled() &&
                _skyShatterCooldown <= 0 &&
                distance >= SkyShatterTriggerMinRange &&
                distance <= SkyShatterTriggerMaxRange,
            ScheduledAttack.LongArcDash =>
                IsLongArcDashEnabled() &&
                _longArcDashCooldown <= 0 &&
                distance >= LongArcDashTriggerMinRange &&
                distance <= LongArcDashTriggerMaxRange,
            ScheduledAttack.HeavySmash =>
                IsHeavySmashEnabled() &&
                _heavySmashCooldown <= 0 &&
                distance <= GiantBoulderMaxRange,
            ScheduledAttack.MountainScoop =>
                IsMountainScoopEnabled() &&
                _mountainScoopCooldown <= 0 &&
                distance <= GiantBoulderMaxRange,
            _ => false,
        };
    }

    private void UpdateDirectorMovement(Player target, float distance, in BossFlightProfile idleMotion)
    {
        if (distance > ChargeStartRange)
        {
            BossMotion.Arrive(
                NPC,
                GetIdleMotionTarget(target, distance, preferApproach: true),
                target.velocity,
                idleMotion);
        }
        else
        {
            float center = (IdleSpacingMinRange + IdleSpacingMaxRange) * 0.5f;
            float half = System.Math.Max(1f, (IdleSpacingMaxRange - IdleSpacingMinRange) * 0.5f);
            float normalized = (distance - center) / half;
            float strength = MathHelper.Clamp(System.Math.Abs(normalized), 0f, 1f);

            if (strength > 0.02f)
            {
                BossMotion.Arrive(
                    NPC,
                    GetIdleMotionTarget(target, distance, preferApproach: false),
                    target.velocity,
                    idleMotion);
            }
            else
            {
                BossMotion.Brake(NPC, idleMotion.Braking, GeneralDamping);
            }
        }

        BossMotion.UpdateBank(NPC, idleMotion.MaxSpeed, 0.12f, 0.14f);
    }
}
