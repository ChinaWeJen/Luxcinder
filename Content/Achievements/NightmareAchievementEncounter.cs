using System.Collections.Generic;
using Luxcinder.Content.NPCs.Bosses.NightmaresNucleus;
using Luxcinder.Content.NPCs.Bosses.NightmaresNucleus.LinkedEntities;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Achievements;

internal sealed class NightmareAchievementEncounter(Vector2 arenaCenter)
{
    internal const float ArenaRadius = 2200f;
    private readonly HashSet<Player> _flawless = [];

    internal void Start()
    {
        foreach (Player player in Main.ActivePlayers)
            if (LuxAchievementProgress.InRange(player, arenaCenter, ArenaRadius))
                _flawless.Add(player);
    }

    internal void Update() => _flawless.RemoveWhere(
        player => !LuxAchievementProgress.InRange(player, arenaCenter, ArenaRadius));

    internal void Invalidate(Player player) => _flawless.Remove(player);

    internal void AwardVictory(NPC npc)
    {
        Update();
        foreach (Player player in Main.ActivePlayers)
        {
            if (!npc.playerInteraction[player.whoAmI] || !LuxAchievementProgress.InRange(player, npc.Center, ArenaRadius))
                continue;
            LuxAchievementProgress.Grant(player, AchievementEvent.EvilBossVictory, 0);
            if (_flawless.Contains(player))
                LuxAchievementProgress.Grant(player, AchievementEvent.FlawlessNightmare);
        }
    }
}

internal sealed class NightmareDamageNPC : GlobalNPC
{
    public override bool InstancePerEntity => true;
    internal NightmaresNucleus Owner { get; private set; }

    public override void OnSpawn(NPC npc, IEntitySource source)
    {
        Owner = npc.ModNPC as NightmaresNucleus;
        if (Owner == null && source is EntitySource_Parent parent)
            Owner = FromEntity(parent.Entity);
    }

    internal static NightmaresNucleus FromEntity(Entity entity) => entity switch
    {
        NPC { ModNPC: NightmaresNucleus boss } => boss,
        NPC { ModNPC: RottenLair } lair when (uint)lair.ai[1] < Main.maxNPCs
            => Main.npc[(int)lair.ai[1]].ModNPC as NightmaresNucleus,
        NPC npc => npc.GetGlobalNPC<NightmareDamageNPC>().Owner,
        Projectile projectile => projectile.GetGlobalProjectile<NightmareDamageProjectile>().Owner,
        _ => null,
    };

    public override void OnKill(NPC npc)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || Owner == null || Owner.NPC == npc || !Owner.NPC.active)
            return;
        foreach (Player player in Main.ActivePlayers)
            if (npc.playerInteraction[player.whoAmI])
                Owner.NPC.playerInteraction[player.whoAmI] = true;
    }
}

internal sealed class NightmareDamageProjectile : GlobalProjectile
{
    public override bool InstancePerEntity => true;
    internal NightmaresNucleus Owner { get; private set; }

    public override void OnSpawn(Projectile projectile, IEntitySource source)
    {
        Owner = source is EntitySource_Parent parent ? NightmareDamageNPC.FromEntity(parent.Entity) : null;
    }
}
