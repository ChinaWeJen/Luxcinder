using System;
using System.Collections.Generic;
using Luxcinder.Content.NPCs.Bosses.AquariusMirus;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Functions.Features.BossIntroductions;

/// <summary>Registers a primary NPC without coupling encounter AI to the entrance renderer.</summary>
public sealed record BossIntroProfile(float PlaybackRate = 1f, string DisplayNameKey = null);

public static class BossIntroRegistry
{
    private static readonly Dictionary<int, BossIntroProfile> Profiles = new();

    public static void Register(int npcType, BossIntroProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if (npcType < 0 || !float.IsFinite(profile.PlaybackRate) || profile.PlaybackRate < 0.5f || profile.PlaybackRate > 2f)
            throw new ArgumentOutOfRangeException(nameof(profile));
        Profiles[npcType] = profile;
    }

    internal static bool TryGet(int type, out BossIntroProfile profile) => Profiles.TryGetValue(type, out profile);
    internal static int Count => Profiles.Count;

    internal static void RegisterLoadedBosses(Mod mod)
    {
        // Enumerate loaded content; disabled encounters must never be resolved with NPCType<T>().
        foreach (ModNPC npc in mod.GetContent<ModNPC>())
        {
            if (!npc.NPC.boss && npc.Name != "NightmaresNucleus")
                continue;
            if (npc.GetType().Namespace?.Contains(".LinkedEntities.", StringComparison.Ordinal) == true
                && npc.Name != "FrostBitingGiantWormHead")
                continue;
            BossIntroProfile profile = npc.Name switch
            {
                // The rendered pose uses the intro tick before AI increments it.
                "AquariusMirus" => new(BossIntroTimeline.FormationEnd * 60f / (AquariusIntroTimeline.RiseEnd + 1)),
                "GolemScorpion" => new(1.08f),
                "FrostBitingGiantWormHead" => new(1f, "Mods.Luxcinder.BossIntroductions.FrostBitingGiantWorm"),
                _ => new()
            };
            Profiles.TryAdd(npc.Type, profile);
        }
    }

    internal static void Clear() => Profiles.Clear();
}
