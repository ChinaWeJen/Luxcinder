#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Luxcinder.Functions.Defs;
using Luxcinder.Functions.LuxScriptV2;
using Luxcinder.Functions.NPCChat;
using Luxcinder.Functions.Net;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Functions.NPCChat.Scripting;

public static class NpcTalkNet
{
    private sealed class ServerSession
    {
        public required int SessionId { get; init; }
        public required int ClientWhoAmI { get; init; }
        public required int HostNpcIndex { get; init; }
        public required string NpcId { get; init; }
        public required string? DefaultPortrait { get; init; }
        public required bool AlsoToTerraChat { get; init; }
        public required LuxScriptV2RuntimeContext Ctx { get; init; }
        public required LuxScriptV2Runner Runner { get; init; }
    }

    private sealed class ClientSession
    {
        public required int SessionId { get; init; }
        public required int HostNpcIndex { get; init; }
        public required string NpcId { get; init; }
        public required string? DefaultPortrait { get; init; }
        public required bool AlsoToTerraChat { get; init; }

        public string Text { get; set; } = "（加载中……）";
        public List<string> Options { get; } = new();
        public bool AwaitingServer { get; set; }
        public bool IsEnded { get; set; }
        public string? EndMessage { get; set; }
    }

    private static readonly Dictionary<(int ClientWhoAmI, int SessionId), ServerSession> ServerSessions = new();
    private static readonly Dictionary<int, ClientSession> ClientSessions = new();

    private static int _nextClientSessionId = 1000;

    public static void ClientStart(Mod mod, NPC npc, string npcId, NpcDefFile def)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient)
            return;

        int sessionId = unchecked((_nextClientSessionId++) ^ Environment.TickCount);
        var session = new ClientSession
        {
            SessionId = sessionId,
            HostNpcIndex = npc.whoAmI,
            NpcId = npcId,
            DefaultPortrait = def.DefaultPortrait,
            AlsoToTerraChat = def.AlsoToTerraChat,
        };
        ClientSessions[sessionId] = session;

        var driver = new DialogueLine(
            () => session.Text,
            () => session.DefaultPortrait
        );

        driver
            .WithOptions(() => session.Options.Select(o => (Func<string>)(() => o)).ToArray())
            .OnSelect(index =>
            {
                if (session.IsEnded || session.AwaitingServer)
                    return;
                session.AwaitingServer = true;
                session.Options.Clear();
                SendSelect(mod, sessionId, index);
            })
            .OnEnd(() =>
            {
                if (session.IsEnded)
                {
                    ClientSessions.Remove(sessionId);
                    NPCChatAPI.Close();
                    return;
                }

                if (session.AwaitingServer)
                    return;

                session.AwaitingServer = true;
                session.Options.Clear();
                SendAdvance(mod, sessionId);
            });

        bool closingSent = false;
        void OnDialogueEnd()
        {
            if (closingSent)
                return;
            closingSent = true;
            NPCChatAPI.OnDialogueEnd -= OnDialogueEnd;
            if (!session.IsEnded)
            {
                ClientSessions.Remove(sessionId);
                SendCancel(mod, sessionId);
            }
        }
        NPCChatAPI.OnDialogueEnd += OnDialogueEnd;

        driver.Then(driver);
        NPCChatAPI.Start(npc, driver);

        SendRequestStart(mod, sessionId, (short)npc.whoAmI, npcId);
    }

    public static void HandlePacket(Mod mod, BinaryReader reader, int whoAmI, LuxPacketId id)
    {
        switch (id)
        {
            case LuxPacketId.NpcTalk_RequestStart:
                HandleServer_RequestStart(mod, reader, whoAmI);
                return;
            case LuxPacketId.NpcTalk_Advance:
                HandleServer_Advance(mod, reader, whoAmI);
                return;
            case LuxPacketId.NpcTalk_Select:
                HandleServer_Select(mod, reader, whoAmI);
                return;
            case LuxPacketId.NpcTalk_Cancel:
                HandleServer_Cancel(mod, reader, whoAmI);
                return;
            case LuxPacketId.NpcTalk_Yield:
                HandleClient_Yield(reader);
                return;
            case LuxPacketId.NpcTalk_End:
                HandleClient_End(reader);
                return;
        }
    }

    private static void SendRequestStart(Mod mod, int sessionId, short hostNpcIndex, string npcId)
    {
        ModPacket p = mod.GetPacket();
        p.Write((byte)LuxPacketId.NpcTalk_RequestStart);
        p.Write(sessionId);
        p.Write(hostNpcIndex);
        p.Write(npcId ?? string.Empty);
        p.Send();
    }

    private static void SendAdvance(Mod mod, int sessionId)
    {
        ModPacket p = mod.GetPacket();
        p.Write((byte)LuxPacketId.NpcTalk_Advance);
        p.Write(sessionId);
        p.Send();
    }

    private static void SendSelect(Mod mod, int sessionId, int optionIndex)
    {
        ModPacket p = mod.GetPacket();
        p.Write((byte)LuxPacketId.NpcTalk_Select);
        p.Write(sessionId);
        p.Write((short)optionIndex);
        p.Send();
    }

    private static void SendCancel(Mod mod, int sessionId)
    {
        ModPacket p = mod.GetPacket();
        p.Write((byte)LuxPacketId.NpcTalk_Cancel);
        p.Write(sessionId);
        p.Send();
    }

    private static void SendYield(Mod mod, int toClient, ServerSession s)
    {
        LuxScriptV2Yield y = s.Runner.CurrentYield;
        ModPacket p = mod.GetPacket();
        p.Write((byte)LuxPacketId.NpcTalk_Yield);
        p.Write(s.SessionId);
        p.Write((byte)y.Kind);
        p.Write(y.Text ?? string.Empty);
        p.Write((short)(y.Options?.Count ?? 0));
        if (y.Options != null)
        {
            foreach (string opt in y.Options)
                p.Write(opt ?? string.Empty);
        }
        p.Send(toClient);

        // terraChat sink: client side Main.NewText handled when receiving yield.
    }

    private static void SendEnd(Mod mod, int toClient, int sessionId, LuxScriptV2EndStatus status, string? message)
    {
        ModPacket p = mod.GetPacket();
        p.Write((byte)LuxPacketId.NpcTalk_End);
        p.Write(sessionId);
        p.Write((byte)status);
        p.Write(message ?? string.Empty);
        p.Send(toClient);
    }

    private static void HandleServer_RequestStart(Mod mod, BinaryReader reader, int whoAmI)
    {
        if (Main.netMode != NetmodeID.Server)
            return;

        int sessionId = reader.ReadInt32();
        short hostNpcIndex = reader.ReadInt16();
        string npcId = reader.ReadString();

        var key = (ClientWhoAmI: whoAmI, SessionId: sessionId);
        ServerSessions.Remove(key);

        if (hostNpcIndex < 0 || hostNpcIndex >= Main.maxNPCs)
        {
            SendEnd(mod, whoAmI, sessionId, LuxScriptV2EndStatus.Faulted, $"hostNpcIndex out of range: {hostNpcIndex}");
            return;
        }

        NPC host = Main.npc[hostNpcIndex];
        if (!host.active)
        {
            SendEnd(mod, whoAmI, sessionId, LuxScriptV2EndStatus.Faulted, $"host NPC not active: {hostNpcIndex}");
            return;
        }

        if (!NpcTalkService.TryResolveTownNpcScript(mod, npcId, out NpcDefFile? def, out string? scriptRel, out string? err) ||
            def == null ||
            string.IsNullOrWhiteSpace(scriptRel))
        {
            SendEnd(mod, whoAmI, sessionId, LuxScriptV2EndStatus.Faulted, err ?? "NpcDef/script not found.");
            return;
        }

        if (!NpcTalkService.TryLoadScriptText(mod, scriptRel!, out string? text, out string? loadError) || text == null)
        {
            SendEnd(mod, whoAmI, sessionId, LuxScriptV2EndStatus.Faulted, loadError ?? "Script load failed.");
            return;
        }

        LuxScriptV2Script script;
        try
        {
            script = LuxScriptV2Parser.Parse(scriptRel!, text);
        }
        catch (Exception ex)
        {
            SendEnd(mod, whoAmI, sessionId, LuxScriptV2EndStatus.Faulted, $"Parse failed: {ex.Message}");
            return;
        }

        if (!LuxScriptV2Validator.TryValidate(script, out string? validateError, out _))
        {
            SendEnd(mod, whoAmI, sessionId, LuxScriptV2EndStatus.Faulted, $"Validate failed: {validateError}");
            return;
        }

        Player player = Main.player[whoAmI];
        var ctx = new LuxScriptV2RuntimeContext(mod, host, player, def.DefaultPortrait);
        var runner = new LuxScriptV2Runner(script, ctx, new LuxScriptV2ActionInvoker());
        try
        {
            runner.Start("npcTalk");
        }
        catch (Exception ex)
        {
            SendEnd(mod, whoAmI, sessionId, LuxScriptV2EndStatus.Faulted, ex.Message);
            return;
        }

        var session = new ServerSession
        {
            SessionId = sessionId,
            ClientWhoAmI = whoAmI,
            HostNpcIndex = hostNpcIndex,
            NpcId = npcId,
            DefaultPortrait = def.DefaultPortrait,
            AlsoToTerraChat = def.AlsoToTerraChat,
            Ctx = ctx,
            Runner = runner,
        };
        ServerSessions[key] = session;

        SendYield(mod, whoAmI, session);
    }

    private static bool TryGetServerSession(int whoAmI, int sessionId, out ServerSession? s)
    {
        s = null;
        if (ServerSessions.TryGetValue((whoAmI, sessionId), out ServerSession? found))
        {
            s = found;
            return true;
        }
        return false;
    }

    private static void HandleServer_Advance(Mod mod, BinaryReader reader, int whoAmI)
    {
        if (Main.netMode != NetmodeID.Server)
            return;

        int sessionId = reader.ReadInt32();
        if (!TryGetServerSession(whoAmI, sessionId, out ServerSession? s) || s == null)
            return;

        s.Runner.Advance();
        if (s.Runner.IsEnded)
        {
            SendEnd(mod, whoAmI, sessionId, s.Runner.EndStatus, s.Runner.EndStatus == LuxScriptV2EndStatus.Faulted ? s.Runner.LastError : null);
            ServerSessions.Remove((whoAmI, sessionId));
            return;
        }

        SendYield(mod, whoAmI, s);
    }

    private static void HandleServer_Select(Mod mod, BinaryReader reader, int whoAmI)
    {
        if (Main.netMode != NetmodeID.Server)
            return;

        int sessionId = reader.ReadInt32();
        short opt = reader.ReadInt16();
        if (!TryGetServerSession(whoAmI, sessionId, out ServerSession? s) || s == null)
            return;

        s.Runner.SelectOption(opt);
        s.Runner.Advance();
        if (s.Runner.IsEnded)
        {
            SendEnd(mod, whoAmI, sessionId, s.Runner.EndStatus, s.Runner.EndStatus == LuxScriptV2EndStatus.Faulted ? s.Runner.LastError : null);
            ServerSessions.Remove((whoAmI, sessionId));
            return;
        }

        SendYield(mod, whoAmI, s);
    }

    private static void HandleServer_Cancel(Mod mod, BinaryReader reader, int whoAmI)
    {
        if (Main.netMode != NetmodeID.Server)
            return;

        int sessionId = reader.ReadInt32();
        if (!TryGetServerSession(whoAmI, sessionId, out ServerSession? s) || s == null)
            return;

        s.Runner.Cancel();
        ServerSessions.Remove((whoAmI, sessionId));
    }

    private static void HandleClient_Yield(BinaryReader reader)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient)
            return;

        int sessionId = reader.ReadInt32();
        LuxScriptV2YieldKind kind = (LuxScriptV2YieldKind)reader.ReadByte();
        string text = reader.ReadString();
        short optCount = reader.ReadInt16();
        var options = new List<string>();
        for (int i = 0; i < optCount; i++)
            options.Add(reader.ReadString());

        if (!ClientSessions.TryGetValue(sessionId, out ClientSession? s) || s == null)
            return;

        s.Text = kind == LuxScriptV2YieldKind.Text ? text : string.Empty;
        s.Options.Clear();
        if (kind == LuxScriptV2YieldKind.Choice)
            s.Options.AddRange(options);

        s.AwaitingServer = false;

        if (s.AlsoToTerraChat && kind == LuxScriptV2YieldKind.Text && !string.IsNullOrWhiteSpace(text))
            Main.NewText(text);
    }

    private static void HandleClient_End(BinaryReader reader)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient)
            return;

        int sessionId = reader.ReadInt32();
        LuxScriptV2EndStatus status = (LuxScriptV2EndStatus)reader.ReadByte();
        string message = reader.ReadString();

        if (!ClientSessions.TryGetValue(sessionId, out ClientSession? s) || s == null)
            return;

        s.IsEnded = true;
        s.AwaitingServer = false;
        s.Options.Clear();
        if (!string.IsNullOrWhiteSpace(message))
        {
            s.Text = $"[NpcTalk] {message}";
            s.EndMessage = message;
        }
        else if (status == LuxScriptV2EndStatus.Faulted)
        {
            s.Text = "[NpcTalk] 脚本运行失败。";
            s.EndMessage = s.Text;
        }
        else
        {
            s.Text = string.Empty;
        }
    }
}
