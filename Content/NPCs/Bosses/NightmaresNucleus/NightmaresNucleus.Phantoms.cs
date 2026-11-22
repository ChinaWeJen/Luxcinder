using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Content.NPCs.Bosses.NightmaresNucleus.LinkedEntities;

namespace Luxcinder.Content.NPCs.Bosses.NightmaresNucleus;

/// <summary>
/// 梦魇核心 V2 · 虚影调度（新案：仅二阶段）：
/// 以本体为中心常驻 4 只抖动虚影，序位固定 0~3（圆周四等分）。
/// 虚影不可被攻击、无接触伤害、与本体共享血条（纯表现分身）。
/// 腐影轰击开场让它们外扩散开（"本体 + 4 虚影散开"）。
/// </summary>
public partial class NightmaresNucleus
{
    private const int PhantomCount = 4;
    private const int PhantomSpawnIntervalTicks = 40;
    private const float PhantomSpawnRadiusPx = 170f;

    private static int PhantomType => ModContent.NPCType<NightmarePhantom>();

    private bool _phantomsSpawned;
    private int _phantomSpawnCooldown;

    private bool IsPhantomPhaseActive => IsEyeAwake
        && !_deathSequenceStarted
        && (NucleusPhase)_combatPhase >= NucleusPhase.SecondPhase;

    /// <summary>每帧维持 4 只虚影（服务器侧权威；客户端靠 SyncNPC）。</summary>
    private void UpdatePhantomCompanions()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        if (!IsPhantomPhaseActive)
        {
            if (_phantomsSpawned)
                ClearPhantoms();
            return;
        }

        int usedMask = 0;
        int alive = 0;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC candidate = Main.npc[i];
            if (!candidate.active || candidate.type != PhantomType || (int)candidate.ai[0] != NPC.whoAmI)
                continue;

            alive++;
            int order = (int)candidate.ai[1];
            if (order >= 0 && order < PhantomCount)
                usedMask |= 1 << order;
        }

        if (alive >= PhantomCount)
        {
            _phantomsSpawned = true;
            return;
        }

        if (_phantomSpawnCooldown > 0)
        {
            _phantomSpawnCooldown--;
            return;
        }

        for (int order = 0; order < PhantomCount; order++)
        {
            if ((usedMask & (1 << order)) != 0)
                continue;

            SpawnPhantom(order);
            _phantomSpawnCooldown = PhantomSpawnIntervalTicks;
            break;
        }
    }

    private void SpawnPhantom(int order)
    {
        Vector2 spawn = NPC.Center
            + (MathHelper.TwoPi * order / PhantomCount).ToRotationVector2() * PhantomSpawnRadiusPx;

        var phantom = NPC.NewNPCDirect(NPC.GetSource_FromAI(), (int)spawn.X, (int)spawn.Y, PhantomType);
        phantom.Center = spawn;
        phantom.ai[0] = NPC.whoAmI;
        phantom.ai[1] = order;
        phantom.netUpdate = true;

        _phantomsSpawned = true;
    }

    /// <summary>腐影轰击开场：4 只虚影外扩散开。</summary>
    private void ScatterPhantoms()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC candidate = Main.npc[i];
            if (!candidate.active || candidate.type != PhantomType || (int)candidate.ai[0] != NPC.whoAmI)
                continue;

            candidate.ai[3] = NightmarePhantom.ScatterTicks;
            candidate.netUpdate = true;
        }
    }

    /// <summary>攻击结束后开启 5 秒虚影受击窗（每只只吃 30% 伤害并转给本体）。</summary>
    private void OpenPhantomHitWindows(int ticks)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC candidate = Main.npc[i];
            if (!candidate.active || candidate.type != PhantomType || (int)candidate.ai[0] != NPC.whoAmI)
                continue;

            if (candidate.ModNPC is NightmarePhantom phantom)
                phantom.OpenHitWindow(ticks);

            candidate.netUpdate = true;
        }
    }

    private void ClearPhantoms()    {
        _phantomsSpawned = false;
        _phantomSpawnCooldown = 0;

        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        int type = PhantomType;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC candidate = Main.npc[i];
            if (!candidate.active || candidate.type != type || (int)candidate.ai[0] != NPC.whoAmI)
                continue;

            candidate.active = false;
            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.SyncNPC, -1, -1, null, i);
        }
    }
}
