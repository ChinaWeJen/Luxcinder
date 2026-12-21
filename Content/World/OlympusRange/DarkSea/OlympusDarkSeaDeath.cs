using Mono.Cecil.Cil;
using MonoMod.Cil;
using Terraria.DataStructures;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace Luxcinder.Content.World.OlympusRange;

[LegacyName("OlympusCrossingDeath")]
internal sealed class OlympusDarkSeaDeath : ModPlayer
{
    private const string RespawnKey = "olympusCrossingRespawn";
    // KillMe only drops inventory or coins for the four defined difficulty values.
    private const int RetainInventory = -1;
    private bool _crossingDeath;

    internal static bool KeepsInventory(Player player) =>
        OlympusIsland.At(player.Center.X) || OlympusNemoPoint.Active || OlympusDarkSea.At(player.Center.X);

    public override void Load()
    {
        IL_Player.KillMe += PatchDeathDrops;
        IL_Player.UpdateDead += PatchRespawn;
        IL_Player.Spawn += PatchIslandSpawn;
    }

    public override void Unload()
    {
        IL_Player.KillMe -= PatchDeathDrops;
        IL_Player.UpdateDead -= PatchRespawn;
        IL_Player.Spawn -= PatchIslandSpawn;
    }

    public override void Kill(double damage, int hitDirection, bool pvp, PlayerDeathReason damageSource)
    {
        _crossingDeath = KeepsInventory(Player);
        if (_crossingDeath && Player.whoAmI == Main.myPlayer)
        {
            Player.lostCoins = 0;
            Player.lostCoinString = Main.ValueToCoins(0);
        }
    }

    public override void OnRespawn()
    {
        if (_crossingDeath && Player.whoAmI == Main.myPlayer && OlympusNemoPoint.Active)
            GetInstance<OlympusVoyage>().ScheduleNemoReturn();
        _crossingDeath = false;
    }

    public override void SaveData(TagCompound tag)
    {
        if (Player.dead && Player.difficulty == PlayerDifficultyID.Hardcore && _crossingDeath)
            tag[RespawnKey] = (byte)1;
    }

    public override void LoadData(TagCompound tag) => _crossingDeath = tag.ContainsKey(RespawnKey);

    private static void PatchDeathDrops(ILContext il) => PatchDifficultyReads(il, (difficulty, player) =>
        KeepsInventory(player) ? RetainInventory : difficulty);

    private static void PatchRespawn(ILContext il) => PatchDifficultyReads(il, (difficulty, player) =>
        difficulty == PlayerDifficultyID.Hardcore && player.GetModPlayer<OlympusDarkSeaDeath>()._crossingDeath
            ? PlayerDifficultyID.SoftCore : difficulty);

    private static void PatchIslandSpawn(ILContext il)
    {
        var cursor = new ILCursor(il);
        cursor.GotoNext(MoveType.After,
            i => i.MatchLdfld<Player>(nameof(Player.SpawnX)),
            i => i.MatchLdcI4(0),
            i => i.OpCode == OpCodes.Blt || i.OpCode == OpCodes.Blt_S);
        cursor.Index -= 2;
        // Treat the bed spawn as unset during revival so vanilla uses the island's harbor spawn.
        cursor.Emit(OpCodes.Ldarg_1);
        cursor.EmitDelegate((int spawnX, PlayerSpawnContext context) =>
            context == PlayerSpawnContext.ReviveFromDeath && OlympusIsland.Active ? -1 : spawnX);
    }

    private static void PatchDifficultyReads(ILContext il, Func<int, Player, int> readDifficulty)
    {
        var cursor = new ILCursor(il);
        while (cursor.TryGotoNext(MoveType.After, i => i.MatchLdfld<Player>(nameof(Player.difficulty))))
        {
            cursor.Emit(OpCodes.Ldarg_0);
            cursor.EmitDelegate(readDifficulty);
        }
    }
}
