#nullable enable
using System;
using System.IO;
using Luxcinder.Functions.Net;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Functions.NPCChat.Scripting;

public static class DialogueStateNet
{
    public static void HandlePacket(Mod mod, BinaryReader reader, int whoAmI, LuxPacketId id)
    {
        if (id == LuxPacketId.Dialogue_PlayerStateFull)
        {
            HandleServer_PlayerStateFull(reader, whoAmI);
            return;
        }

        if (id == LuxPacketId.Dialogue_StateDelta)
        {
            HandleClient_StateDelta(reader);
            return;
        }
    }

    private static void HandleClient_StateDelta(BinaryReader reader)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient)
            return;

        DialogueStateDeltaKind kind = (DialogueStateDeltaKind)reader.ReadByte();
        string key = reader.ReadString();

        switch (kind)
        {
            case DialogueStateDeltaKind.PlayerFlag:
            {
                bool value = reader.ReadBoolean();
                Main.LocalPlayer.GetModPlayer<DialogueStatePlayer>().ApplyNetFlag(key, value);
                return;
            }
            case DialogueStateDeltaKind.PlayerVar:
            {
                bool hasValue = reader.ReadBoolean();
                string? v = hasValue ? reader.ReadString() : null;
                Main.LocalPlayer.GetModPlayer<DialogueStatePlayer>().ApplyNetVar(key, v);
                return;
            }
            case DialogueStateDeltaKind.WorldFlag:
            {
                bool value = reader.ReadBoolean();
                ModContent.GetInstance<DialogueStateSystem>().ApplyNetFlag(key, value);
                return;
            }
            case DialogueStateDeltaKind.WorldVar:
            {
                bool hasValue = reader.ReadBoolean();
                string? v = hasValue ? reader.ReadString() : null;
                ModContent.GetInstance<DialogueStateSystem>().ApplyNetVar(key, v);
                return;
            }
        }
    }

    private static void HandleServer_PlayerStateFull(BinaryReader reader, int whoAmI)
    {
        if (Main.netMode != NetmodeID.Server)
            return;

        Player player = Main.player[whoAmI];
        DialogueStatePlayer state = player.GetModPlayer<DialogueStatePlayer>();
        state.ClearForNetSync();

        int flagCount = ClampCount(reader.ReadInt32());
        for (int i = 0; i < flagCount; i++)
            state.SetFlag(reader.ReadString());

        int varCount = ClampCount(reader.ReadInt32());
        for (int i = 0; i < varCount; i++)
        {
            string k = reader.ReadString();
            string v = reader.ReadString();
            state.SetVar(k, v);
        }
    }

    private static int ClampCount(int count) => count < 0 ? 0 : Math.Min(count, 2048);
}
