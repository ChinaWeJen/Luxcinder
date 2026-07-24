using Luxcinder.Content.Buffs;
using Luxcinder.Content.NPCs.Bosses.NightmaresNucleus;
using Luxcinder.Content.NPCs.Bosses.NightmaresNucleus.LinkedEntities;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Players;

public sealed class RottingFearPlayer : ModPlayer
{
    private const int BuffDuration = 20 * 60;
    private const int MaxStacks = 6;

    private int _stacks;

    public int Stacks => _stacks;

    public static int GetStacks(Player player)
    {
        return player?.GetModPlayer<RottingFearPlayer>()._stacks ?? 0;
    }

    public static void TryApplyFromLaser(Player target, Projectile source)
    {
        if (target is null || !target.active)
            return;

        if (Main.netMode == NetmodeID.MultiplayerClient && target.whoAmI != Main.myPlayer)
            return;

        target.GetModPlayer<RottingFearPlayer>().ApplyFromLaser(source);
    }

    public override void PostUpdateBuffs()
    {
        if (_stacks <= 0)
        {
            ClearAllRottingFearBuffs();
            return;
        }

        if (!HasAnyRottingFearBuff(out int timeLeft))
        {
            _stacks = 0;
            return;
        }

        int expected = GetBuffTypeForStacks(_stacks);
        if (expected == 0)
        {
            _stacks = 0;
            ClearAllRottingFearBuffs();
            return;
        }

        if (!Player.HasBuff(expected))
            EnsureBuffVisual(Math.Max(2, timeLeft));
    }

    public override void PostUpdateMiscEffects()
    {
        if (_stacks <= 0)
            return;

        if (_stacks <= 3)
            Player.moveSpeed -= 0.05f;
        else if (_stacks <= 5)
            Player.GetDamage(DamageClass.Generic) -= 0.10f;
    }

    public override void UpdateDead()
    {
        _stacks = 0;
        ClearAllRottingFearBuffs();
    }

    private void ApplyFromLaser(Projectile source)
    {
        if (!CanApply())
            return;

        if (_stacks >= MaxStacks)
        {
            TriggerFinal(source);
            _stacks = 0;
            ClearAllRottingFearBuffs();
            return;
        }

        _stacks = Math.Min(MaxStacks, _stacks + 1);
        EnsureBuffVisual(BuffDuration);
    }

    private bool CanApply()
    {
        return !Player.buffImmune[ModContent.BuffType<RottingFearLow>()]
            && !Player.buffImmune[ModContent.BuffType<RottingFearMid>()]
            && !Player.buffImmune[ModContent.BuffType<RottingFearHigh>()];
    }

    private void TriggerFinal(Projectile source)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            int bossId = NPC.FindFirstNPC(ModContent.NPCType<NightmaresNucleus>());
            if (bossId >= 0)
            {
                var grasp = NPC.NewNPCDirect(Player.GetSource_FromThis(), source.Center,
                    ModContent.NPCType<NightmaresNucleusGrasp>());
                grasp.ai[0] = bossId;
                grasp.netUpdate = true;
            }
        }

        ApplyTrueDamage(20);
    }

    private void ApplyTrueDamage(int damage)
    {
        if (damage <= 0 || Player.dead)
            return;

        Player.statLife = Math.Max(0, Player.statLife - damage);
        Player.lifeRegenTime = 0;
        if (Player.statLife <= 0)
            Player.statLife = 0;

        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.SyncPlayer, -1, -1, null, Player.whoAmI);
    }

    private void EnsureBuffVisual(int duration)
    {
        int expected = GetBuffTypeForStacks(_stacks);
        if (expected == 0)
        {
            ClearAllRottingFearBuffs();
            return;
        }

        int timeLeft = Math.Max(duration, GetRottingFearTimeLeft());
        RemoveRottingFearBuffsExcept(expected);
        Player.AddBuff(expected, timeLeft);
    }

    private static int GetBuffTypeForStacks(int stacks)
    {
        if (stacks <= 0)
            return 0;
        if (stacks <= 3)
            return ModContent.BuffType<RottingFearLow>();
        if (stacks <= 5)
            return ModContent.BuffType<RottingFearMid>();
        return ModContent.BuffType<RottingFearHigh>();
    }

    private int GetRottingFearTimeLeft()
    {
        int timeLeft = 0;
        foreach (int type in RottingFearBuffTypes.All)
        {
            int index = Player.FindBuffIndex(type);
            if (index >= 0)
                timeLeft = Math.Max(timeLeft, Player.buffTime[index]);
        }
        return timeLeft;
    }

    private bool HasAnyRottingFearBuff(out int timeLeft)
    {
        timeLeft = GetRottingFearTimeLeft();
        return timeLeft > 0;
    }

    private void ClearAllRottingFearBuffs()
    {
        foreach (int type in RottingFearBuffTypes.All)
            Player.ClearBuff(type);
    }

    private void RemoveRottingFearBuffsExcept(int keepType)
    {
        foreach (int type in RottingFearBuffTypes.All)
        {
            if (type != keepType)
                Player.ClearBuff(type);
        }
    }
}
