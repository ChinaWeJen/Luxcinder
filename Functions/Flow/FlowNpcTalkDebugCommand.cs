#nullable enable
using System;
using System.Globalization;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Functions.Flow;

public sealed class FlowNpcTalkDebugCommand : ModCommand
{
    public override string Command => "flow_npctalk";
    public override CommandType Type => CommandType.Chat;
    public override string Usage => "/flow_npctalk <TargetNpcId> [HostNpcIndex]";
    public override string Description =>
        "用任意当前世界的 NPC 作为宿主，运行指定 TargetNpcId 的 Flow npcTalk binding（用于策划内容调试）。";

    public override void Action(CommandCaller caller, string input, string[] args)
    {
        if (Main.netMode == NetmodeID.Server)
        {
            caller.Reply("[Flow] 该命令仅在客户端可用。");
            return;
        }

        if (caller.Player == null)
        {
            caller.Reply("[Flow] 找不到玩家上下文。");
            return;
        }

        if (args.Length < 1 || string.IsNullOrWhiteSpace(args[0]))
        {
            caller.Reply($"[Flow] 用法：{Usage}");
            return;
        }

        string targetNpcId = args[0].Trim();
        NPC? host = TryResolveHostNpc(caller.Player, args.Length >= 2 ? args[1] : null, out string? hostErr);
        if (host == null)
        {
            caller.Reply($"[Flow] 宿主 NPC 无效：{hostErr}");
            return;
        }

        if (!FlowNpcChatRouter.TryStartNpcTalk(Mod, host, targetNpcId))
        {
            caller.Reply($"[Flow] 启动失败：npcId={targetNpcId}（检查 Bindings/NPC/{targetNpcId}.json 是否存在且 trigger= npcTalk）");
        }
    }

    private static NPC? TryResolveHostNpc(Player player, string? hostNpcIndexArg, out string? error)
    {
        error = null;

        if (!string.IsNullOrWhiteSpace(hostNpcIndexArg))
        {
            if (!int.TryParse(hostNpcIndexArg, NumberStyles.Integer, CultureInfo.InvariantCulture, out int idx))
            {
                error = $"HostNpcIndex 不是整数：{hostNpcIndexArg}";
                return null;
            }

            if (idx < 0 || idx >= Main.maxNPCs)
            {
                error = $"HostNpcIndex 超出范围：{idx}";
                return null;
            }

            NPC npc = Main.npc[idx];
            if (!npc.active)
            {
                error = $"宿主 NPC 未激活：{idx}";
                return null;
            }

            return npc;
        }

        if (player.talkNPC >= 0 && player.talkNPC < Main.maxNPCs)
        {
            NPC talk = Main.npc[player.talkNPC];
            if (talk.active)
                return talk;
        }

        // Fallback: nearest active NPC (prefer town NPCs).
        NPC? nearestTown = null;
        float nearestTownDist = float.MaxValue;
        NPC? nearestAny = null;
        float nearestAnyDist = float.MaxValue;

        Vector2 p = player.Center;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active)
                continue;

            float d = Vector2.DistanceSquared(p, npc.Center);
            if (d < nearestAnyDist)
            {
                nearestAny = npc;
                nearestAnyDist = d;
            }

            if (npc.townNPC && d < nearestTownDist)
            {
                nearestTown = npc;
                nearestTownDist = d;
            }
        }

        if (nearestTown != null)
            return nearestTown;
        if (nearestAny != null)
            return nearestAny;

        error = "世界里没有任何 active NPC。";
        return null;
    }
}
