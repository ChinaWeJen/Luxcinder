#if !LUXCINDER_PRODUCTION
using System;
using Terraria;
using Terraria.ID;
using Luxcinder.Functions.AuthoritySkill;

namespace Luxcinder.Content.NPCs.Bosses.AquariusMirus;

public sealed partial class AquariusMirus
{
    internal string DevelopmentAttack => _fenceActive ? "fence" : _lockActive ? "lock" : _sideActive ? "side"
        : AuthoritySkillSystem.IsActiveForNpc(NPC.whoAmI) ? "ritual" : FindOwnedTrident()?.BlocksNextRitual == true ? "trident" : "idle";
    internal string DevelopmentReplay(string attack)
    {
        if (Main.netMode != NetmodeID.SinglePlayer || NPC.ai[3] != 2f)
            throw new InvalidOperationException("请等待 Boss 入场或转阶段结束。");
        if (attack == "current") attack = DevelopmentAttack;
        if (attack is not ("fence" or "lock" or "side" or "trident" or "ritual" or "stop"))
            throw new ArgumentException("请选择围栏、锁定激光或光路解谜。");
        var trident = FindOwnedTrident();
        if (trident?.IsEmerging == true) throw new InvalidOperationException("请等待三叉戟出场结束。");
        if (attack == "trident" && trident == null) throw new InvalidOperationException("当前阶段没有三叉戟。");
        AuthoritySkillSystem.CancelDevelopmentEncounter();
        _fenceActive = _lockActive = _sideActive = false;
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            var projectile = Main.projectile[i];
            if (projectile.active && projectile.ai[0] == NPC.whoAmI + 1
                && projectile.ModProjectile is AquariusLaserFence or AquariusLockRay) projectile.Kill();
            else if (projectile.active && trident != null && projectile.ai[0] == trident.NPC.whoAmI + 1
                && projectile.ModProjectile is GloomSeaTridentHazard) projectile.Kill();
        }
        trident?.DevelopmentResetAttack(NPC);
        _tridentSealActive = false;
        _ritualInFlight = 0;
        _ritualRetry = 0;
        _miniResolved = false;
        _trialSerial++;
        ResetLockPillarHistory();
        _ritualPending = 0;
        _ritualConsumed |= LightConnectionSchedule.ObserveThresholds(NPC.life, NPC.lifeMax, 0, 0);
        _normalCommitted = false;
        _fenceUsed = false;
        _fenceInterval = attack != "trident";
        NPC.ai[0] = 60;
        _attackRest = attack == "stop" ? 300 : 0;
        _attackCycle = attack == "lock" ? 1 : attack == "side" ? 2 : attack == "trident" ? 3 : 0;
        if (attack == "ritual" && !AuthoritySkillSystem.StartForBoss(Mod, NPC.whoAmI, 4))
            throw new InvalidOperationException("光路尚未就绪，请确认四根石柱存在且玩家在附近。");
        NPC.netUpdate = true;
        return attack == "stop" ? "攻击已清理，暂停出招 5 秒" : "攻击已重置并排入下一帧：" + attack;
    }
}

public sealed partial class GloomSeaTrident
{
    internal void DevelopmentResetAttack(NPC owner)
    {
        ChangeState(TridentState.Following);
        NPC.ai[2] = GloomSeaTridentTimeline.FollowTicks;
        NPC.ai[3] = 0;
        NPC.Center = owner.Center + GloomSeaTridentTimeline.FormationOffset;
        _lastCenter = NPC.Center;
        _grounded = false;
        _fallVelocity = Microsoft.Xna.Framework.Vector2.Zero;
        NPC.velocity = Microsoft.Xna.Framework.Vector2.Zero;
        NPC.Opacity = 1;
    }
}
#endif
