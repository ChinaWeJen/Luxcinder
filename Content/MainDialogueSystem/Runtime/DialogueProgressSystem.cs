#nullable enable
using System;
using System.Collections.Generic;
using Luxcinder.Content.DialogueSystem.RaniaDialogue;
using Luxcinder.Functions.Networking;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Content.MainDialogueSystem.Runtime;

internal sealed class DialogueProgressSystem : ModSystem
{
    private const int MaxReturnStackCount = 16;
    private const int MaxExhaustedCount = 128;

    private static int _pendingNpcWho = -1;
    private static string _pendingScriptKey = string.Empty;
    private static DialogueProgressSnapshot? _pendingSnapshot;

    public override void Load()
    {
        DialogueAPI.TryRestoreState -= TryRestoreState;
        DialogueAPI.TryRestoreState += TryRestoreState;

        DialogueAPI.OnParagraphChanged -= OnParagraphChanged;
        DialogueAPI.OnParagraphChanged += OnParagraphChanged;

        DialogueAPI.OnDialogueReachedEnd -= OnDialogueReachedEnd;
        DialogueAPI.OnDialogueReachedEnd += OnDialogueReachedEnd;
    }

    public override void Unload()
    {
        DialogueAPI.TryRestoreState -= TryRestoreState;
        DialogueAPI.OnParagraphChanged -= OnParagraphChanged;
        DialogueAPI.OnDialogueReachedEnd -= OnDialogueReachedEnd;
    }

    public override void OnWorldLoad()
    {
        _pendingNpcWho = -1;
        _pendingScriptKey = string.Empty;
        _pendingSnapshot = null;
    }

    public override void OnWorldUnload()
    {
        _pendingNpcWho = -1;
        _pendingScriptKey = string.Empty;
        _pendingSnapshot = null;
    }

    internal static void SetPendingNetRestore(int npcWho, string scriptPath, DialogueProgressSnapshot? snapshot)
    {
        _pendingNpcWho = npcWho;
        _pendingScriptKey = DialogueProgressSnapshot.NormalizeScriptKey(scriptPath);
        _pendingSnapshot = snapshot;
    }

    internal static void ResetClientStateForNpc(int npcType)
    {
        bool pendingMatches = _pendingNpcWho >= 0 &&
                              _pendingNpcWho < Main.maxNPCs &&
                              Main.npc[_pendingNpcWho].active &&
                              Main.npc[_pendingNpcWho].type == npcType;
        if (pendingMatches)
        {
            _pendingNpcWho = -1;
            _pendingScriptKey = string.Empty;
            _pendingSnapshot = null;
        }

        NPC? target = DialogueAPI.TargetNPC;
        if (target != null && target.type == npcType)
            DialogueAPI.Close();
    }

    private static bool TryRestoreState(DialogueState state, NPC npc)
    {
        if (state == null || npc == null)
            return false;

        if (Main.netMode == Terraria.ID.NetmodeID.MultiplayerClient)
        {
            var snap = _pendingSnapshot;
            if (snap == null)
                return false;

            if (npc.whoAmI != _pendingNpcWho)
                return false;

            string key = DialogueProgressSnapshot.NormalizeScriptKey(state.Script?.SourcePath ?? string.Empty);
            if (!string.Equals(key, _pendingScriptKey, StringComparison.OrdinalIgnoreCase))
                return false;

            bool ok = RestoreSnapshot(state, snap);

            _pendingNpcWho = -1;
            _pendingScriptKey = string.Empty;
            _pendingSnapshot = null;
            return ok;
        }

        if (Main.netMode == Terraria.ID.NetmodeID.Server)
            return false;

        // Singleplayer: restore from world-shared save data
        var world = ModContent.GetInstance<DialogueProgressWorldSystem>();
        string scriptKey = DialogueProgressSnapshot.NormalizeScriptKey(state.Script?.SourcePath ?? string.Empty);
        if (!world.TryGet(Main.LocalPlayer.name, npc.type, scriptKey, out var snapshot) || snapshot == null)
            return false;

        return RestoreSnapshot(state, snapshot);
    }

    private static bool RestoreSnapshot(DialogueState state, DialogueProgressSnapshot snapshot)
    {
        // A removed Rania paragraph may share its old index with a new quest action.
        int index = !string.IsNullOrEmpty(snapshot.ParagraphName) &&
            RaniaDialogueService.IsRaniaDialogueScript(snapshot.ScriptKey)
            ? -1
            : snapshot.ParagraphIndex;
        if (!state.TryRestoreParagraph(snapshot.ParagraphName, index))
            return false;

        state.RestoreStacks(snapshot.ReturnStack, snapshot.ExhaustedOptions);
        return true;
    }

    private static void OnParagraphChanged(Core.DialogueParagraph paragraph)
    {
        if (Main.netMode == Terraria.ID.NetmodeID.Server)
            return;

        var state = DialogueAPI.State;
        var npc = DialogueAPI.TargetNPC;
        if (state == null || npc == null)
            return;

        string scriptKey = DialogueProgressSnapshot.NormalizeScriptKey(state.Script?.SourcePath ?? string.Empty);
        if (string.IsNullOrWhiteSpace(scriptKey))
            return;

        var snap = new DialogueProgressSnapshot
        {
            ScriptKey = scriptKey,
            NpcType = npc.type,
            ParagraphIndex = paragraph?.Index ?? state.GetCurrentParagraphIndexSafe(),
            ParagraphName = paragraph?.Name ?? state.GetCurrentParagraphNameSafe(),
            ReturnStack = new List<string>(ClampList(state.GetReturnStackSnapshot(), MaxReturnStackCount)),
            ExhaustedOptions = new List<string>(ClampList(state.GetExhaustedOptionsSnapshot(), MaxExhaustedCount)),
        };

        if (Main.netMode == Terraria.ID.NetmodeID.MultiplayerClient)
        {
            LuxNet.SendDialogueProgressUpdate(ModContent.GetInstance<Luxcinder>(), npc.whoAmI, snap);
            return;
        }

        ModContent.GetInstance<DialogueProgressWorldSystem>().Set(Main.LocalPlayer.name, snap);
    }

    private static void OnDialogueReachedEnd(Core.DialogueScript script, NPC npc)
    {
        if (Main.netMode == Terraria.ID.NetmodeID.Server)
            return;

        if (script == null || npc == null)
            return;

        string scriptKey = DialogueProgressSnapshot.NormalizeScriptKey(script.SourcePath ?? string.Empty);
        if (string.IsNullOrWhiteSpace(scriptKey))
            return;

        if (Main.netMode == Terraria.ID.NetmodeID.MultiplayerClient)
        {
            LuxNet.SendDialogueProgressClear(ModContent.GetInstance<Luxcinder>(), npc.whoAmI, scriptKey);
            return;
        }

        ModContent.GetInstance<DialogueProgressWorldSystem>().Clear(Main.LocalPlayer.name, npc.type, scriptKey);
    }

    private static IEnumerable<string> ClampList(string[] values, int maxCount)
    {
        if (values == null || values.Length == 0)
            yield break;

        int count = 0;
        for (int i = 0; i < values.Length; i++)
        {
            if (count >= maxCount)
                yield break;

            string s = values[i];
            if (string.IsNullOrWhiteSpace(s))
                continue;

            yield return s;
            count++;
        }
    }
}
