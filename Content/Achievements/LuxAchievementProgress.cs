using System.IO;
using Luxcinder.Content.NPCs.TownNPCs.Rania;
using Luxcinder.Content.World.OlympusRange;
using Luxcinder.Functions.Features.Missions.API;
using Luxcinder.Functions.Networking;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Achievements;

internal enum AchievementEvent : byte
{
    Landfall,
    RaniaArrival,
    Books,
    Shelter,
    Investigation,
    Purification,
    Ruin,
    SteelCharge,
    NestVictory,
    FlawlessNightmare,
    EvilBossVictory,
}

internal sealed class LuxAchievementProgress : ModPlayer
{
    private byte _visitedRegions;
    internal bool DeliveredRaniaBook { get; set; }

    public override void OnEnterWorld()
    {
        _visitedRegions = 0;
        DeliveredRaniaBook = false;
        MarkLocal<ThreeBooksForRania>(0);
    }

    public override void PlayerDisconnect()
    {
        _visitedRegions = 0;
        DeliveredRaniaBook = false;
    }

    public override void OnHurt(Player.HurtInfo info)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || info.Damage <= 0)
            return;

        var source = info.DamageSource;
        if ((uint)source.SourceNPCIndex < Main.maxNPCs)
        {
            NightmareDamageNPC.FromEntity(Main.npc[source.SourceNPCIndex])?.AchievementEncounter?.Invalidate(Player);
            return;
        }
        if (source.SourceProjectileType == 0)
            return;
        if ((uint)source.SourceProjectileLocalIndex < Main.maxProjectiles &&
            Main.projectile[source.SourceProjectileLocalIndex] is { } projectile &&
            projectile.type == source.SourceProjectileType &&
            NightmareDamageNPC.FromEntity(projectile) is { } boss)
        {
            boss.AchievementEncounter?.Invalidate(Player);
            return;
        }

        // The hurt message carries the projectile slot of the player who was hit.
        // A different slot may hold that server-owned projectile on the server.
        foreach (Projectile candidate in Main.ActiveProjectiles)
            if (candidate.type == source.SourceProjectileType)
                NightmareDamageNPC.FromEntity(candidate)?.AchievementEncounter?.Invalidate(Player);
    }

    public override void PostUpdate()
    {
        if (Main.netMode != NetmodeID.MultiplayerClient && !Player.dead && !Player.ghost &&
            OlympusIsland.Present && _visitedRegions != 15 && Main.GameUpdateCount % 15 == 0 &&
            OlympusIslandExplorationWorld.TryGetRuinRegion(Player.Center.ToTileCoordinates(), out byte region))
        {
            byte bit = (byte)(1 << region);
            if ((_visitedRegions & bit) == 0)
            {
                _visitedRegions |= bit;
                Grant(Player, AchievementEvent.Ruin, region);
            }
        }

        if (Main.netMode != NetmodeID.Server && Player.whoAmI == Main.myPlayer)
        {
            if (Player.active && !Player.dead && !Player.ghost && OlympusDarkSea.At(Player.Center.X))
                MarkLocal<DarkSeaDomain>();

            if (Main.GameUpdateCount % 30 == 0)
                MarkLocal<ThreeBooksForRania>((byte)System.Math.Min(2, BookCount));
        }
    }

    private static int BookCount =>
        (LuxcinderWorld.raniaHelpBookEncyclopediaTurnedIn ? 1 : 0) +
        (LuxcinderWorld.raniaHelpBookScienceTechTurnedIn ? 1 : 0) +
        (LuxcinderWorld.raniaHelpBookSurvivalGuideTurnedIn ? 1 : 0);

    internal static bool InRange(Player player, Vector2 center, float range) =>
        player is { active: true, dead: false, ghost: false } &&
        Vector2.DistanceSquared(player.Center, center) <= range * range;

    internal static void RaniaArrived(Vector2 center)
    {
        foreach (Player player in Main.ActivePlayers)
            if (InRange(player, center, 1000f))
                Grant(player, AchievementEvent.RaniaArrival);
    }

    internal static void OnRaniaDialogue(Player player)
    {
        if (LuxcinderWorld.raniaArrived && LuxcinderWorld.ancientDeepLightPortalActivated)
            Grant(player, AchievementEvent.RaniaArrival);
        foreach (string missionId in RaniaMissionsWithAchievements)
            if (MissionAPI.IsCompleted(missionId))
                GrantMission(player, missionId);
    }

    private static readonly string[] RaniaMissionsWithAchievements =
        [RaniaMissions.Help, RaniaMissions.Tower, RaniaMissions.Chase, RaniaMissions.Shimmer];

    internal static void MissionCompleted(Player completingPlayer, string missionId)
    {
        if (System.Array.IndexOf(RaniaMissionsWithAchievements, missionId) < 0)
            return;

        foreach (Player player in Main.ActivePlayers)
            if (player == completingPlayer || InRange(player, completingPlayer.Center, 640f) ||
                (missionId == RaniaMissions.Help && player.GetModPlayer<LuxAchievementProgress>().DeliveredRaniaBook))
                GrantMission(player, missionId);
    }

    private static void GrantMission(Player player, string missionId)
    {
        switch (missionId)
        {
            case RaniaMissions.Help: Grant(player, AchievementEvent.Books, 3); break;
            case RaniaMissions.Tower: Grant(player, AchievementEvent.Shelter); break;
            case RaniaMissions.Chase: Grant(player, AchievementEvent.Investigation); break;
            case RaniaMissions.Shimmer: Grant(player, AchievementEvent.Purification); break;
        }
    }

    internal static void Grant(Player player, AchievementEvent achievement, byte step = 0)
    {
        if (Main.netMode == NetmodeID.Server)
        {
            var mod = ModContent.GetInstance<Luxcinder>();
            if (!player.active || LuxNet.GetPacketSafe(mod) is not ModPacket packet)
                return;
            packet.Write((byte)LuxPacketId.Achievement_Progress);
            packet.Write((byte)achievement);
            packet.Write(step);
            packet.Send(player.whoAmI);
        }
        else if (player.whoAmI == Main.myPlayer)
            Apply(achievement, step);
    }

    internal static void Receive(BinaryReader reader)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            Apply((AchievementEvent)reader.ReadByte(), reader.ReadByte());
    }

    private static void Apply(AchievementEvent achievement, byte step)
    {
        switch (achievement)
        {
            case AchievementEvent.Landfall: MarkLocal<OlympusLandfall>(); break;
            case AchievementEvent.RaniaArrival: MarkLocal<DeepLightAwakens>(); break;
            case AchievementEvent.Books: MarkLocal<ThreeBooksForRania>(step); break;
            case AchievementEvent.Shelter: MarkLocal<GlimmerShelter>(); break;
            case AchievementEvent.Investigation: MarkLocal<EvilInvestigation>(); break;
            case AchievementEvent.Purification: MarkLocal<ShimmerPurification>(); break;
            case AchievementEvent.Ruin: MarkLocal<FourCornersOfOlympus>(step); break;
            case AchievementEvent.SteelCharge: MarkLocal<ForgedSteelCharge>(); break;
            case AchievementEvent.NestVictory: MarkLocal<KnockOnSilk>(); break;
            case AchievementEvent.FlawlessNightmare: MarkLocal<LastNightmare>(); break;
            case AchievementEvent.EvilBossVictory: MarkLocal<TwoSidesOfTheDark>(step); break;
        }
    }

    private static void MarkLocal<T>(byte step = 0) where T : LuxAchievement
    {
        if (LuxAchievement.Enabled && ModContent.GetInstance<T>() is { Achievement.IsCompleted: false } achievement)
            achievement.Mark(step);
    }
}
