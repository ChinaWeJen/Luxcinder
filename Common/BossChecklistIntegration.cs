using System.Collections.Generic;
using Terraria.ModLoader;
using Luxcinder.Content.NPCs.Bosses.GolemScorpion;
using Luxcinder.Content.NPCs.Bosses.NightmaresNucleus;

namespace Luxcinder.Common;

public sealed class BossChecklistIntegration : ModSystem
{
    public override void PostSetupContent()
    {
        if (!ModLoader.TryGetMod("BossChecklist", out Mod bossChecklist))
            return;

        bossChecklist.Call(
            "LogBoss",
            Mod,
            nameof(GolemScorpion),
            1.5f,
            () => LuxcinderWorld.strangeStoneDefeated,
            ModContent.NPCType<GolemScorpion>(),
            new Dictionary<string, object>()
        );

        bossChecklist.Call(
            "LogBoss",
            Mod,
            nameof(NightmaresNucleus),
            3.5f,
            () => LuxcinderWorld.downedNightmaresNucleus,
            ModContent.NPCType<NightmaresNucleus>(),
            new Dictionary<string, object>()
        );
    }
}
