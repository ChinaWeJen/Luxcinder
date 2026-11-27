using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Luxcinder.Common;
using Luxcinder.Common.Systems;

namespace Luxcinder.Content.NPCs.Bosses.NightmaresNucleus;

public sealed class NightmaresNucleusSummon : ModNPC
{
    private const float NaturalSpawnChance = 0.02f;
    private const int SurfaceCoreGroundSearchTiles = 12;
    private const float SurfaceParticipantRange = 100 * 16f;

    public override string Texture => "Luxcinder/Content/NPCs/Bosses/NightmaresNucleus/NightmareShard";

    public override bool IsLoadingEnabled(Mod mod) => BossContentAvailability.NightmaresNucleus;

    public override void SetDefaults()
    {
        NPC.width = 28;
        NPC.height = 28;
        NPC.damage = 0;
        NPC.defense = 0;
        NPC.lifeMax = 100;
        NPC.value = 0f;
        NPC.knockBackResist = 0f;
        NPC.aiStyle = -1;
        NPC.noGravity = false;
        NPC.noTileCollide = false;
        NPC.netAlways = true;
        NPC.HitSound = SoundID.NPCHit5;
        NPC.DeathSound = SoundID.NPCDeath6;
    }

    public override void OnSpawn(IEntitySource source)
    {
        // SpawnOnPlayer can place the NPC in the air; snap it to the nearest floor.
        GroundSnapper.TrySnapToGround(NPC, maxTiles: 500);
        NPC.velocity = Vector2.Zero;
        NPC.netUpdate = true;
    }

    public override void AI()
    {
        NPC.velocity.X = 0f;
        NPC.rotation = 0f;
    }

    public override bool CanHitPlayer(Player target, ref int cooldownSlot) => false;

    public override float SpawnChance(NPCSpawnInfo spawnInfo)
    {
        if (!spawnInfo.Player.ZoneCorrupt
            || !spawnInfo.Player.ZoneOverworldHeight
            || spawnInfo.PlayerSafe
            || NPC.AnyNPCs(Type)
            || NPC.AnyNPCs(ModContent.NPCType<NightmaresNucleus>()))
        {
            return 0f;
        }

        Vector2 ground = new(spawnInfo.SpawnTileX * 16f + 8f, spawnInfo.SpawnTileY * 16f);
        return NightmarePlaceCorruptionGen.UsesSurfaceFallback && HasSurfaceClearance(ground)
            ? NaturalSpawnChance : 0f;
    }

    internal static bool IsSurfaceParticipant(Player player) =>
        player is { active: true, dead: false, ghost: false, ZoneCorrupt: true, ZoneOverworldHeight: true };

    internal static bool TryFindSurfaceCoreGround(Player player, out Vector2 ground)
    {
        ground = default;
        return IsSurfaceParticipant(player)
            && GroundSnapper.TryFindGroundBelow(player.Center, SurfaceCoreGroundSearchTiles, out ground)
            && HasSurfaceClearance(ground);
    }

    private static bool HasSurfaceClearance(Vector2 ground)
    {
        // The boss anchors above the core. An overhang would put its eye behind solid tiles.
        Vector2 topLeft = ground - new Vector2(9 * 16f, 36 * 16f);
        return WorldGen.InWorld((int)(ground.X / 16f), (int)(ground.Y / 16f), 44)
            && !Collision.SolidCollision(topLeft, 18 * 16, 35 * 16);
    }

    public override void OnKill()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        int bossType = ModContent.NPCType<NightmaresNucleus>();
        if (NPC.AnyNPCs(bossType))
            return;

        if (!AnyPlayerCanAwakenCore())
        {
            NotifySummonBlocked();
            return;
        }

        Vector2 corePos = NPC.Center;
        int lairType = ModContent.NPCType<global::Luxcinder.Content.NPCs.Bosses.NightmaresNucleus.LinkedEntities.RottenLair>();
        NPC lair = NPC.NewNPCDirect(NPC.GetSource_Death(), (int)corePos.X, (int)corePos.Y, lairType);
        lair.Center = corePos;
        lair.netUpdate = true;
        if (lair.ModNPC is global::Luxcinder.Content.NPCs.Bosses.NightmaresNucleus.LinkedEntities.RottenLair rl)
            rl.PlaceAtSpawn();

        Vector2 bossPos = lair.Center - new Vector2(-1 * 16f, 17 * 16f + lair.height / 2f);
        NPC boss = NPC.NewNPCDirect(NPC.GetSource_Death(), (int)bossPos.X, (int)bossPos.Y, bossType);
        boss.Center = bossPos;
        boss.TargetClosest(faceTarget: false);
        boss.netUpdate = true;

        lair.ai[1] = boss.whoAmI;
        lair.netUpdate = true;
        if (boss.ModNPC is NightmaresNucleus bossNucleus)
            bossNucleus.MarkRottenLairSpawned();

        if (Main.netMode == NetmodeID.Server)
        {
            NetMessage.SendData(MessageID.SyncNPC, number: lair.whoAmI);
            NetMessage.SendData(MessageID.SyncNPC, number: boss.whoAmI);
        }
    }

    private bool AnyPlayerCanAwakenCore()
    {
        bool surface = NightmarePlaceCorruptionGen.UsesSurfaceFallback;
        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Player player = Main.player[i];
            if (player is not { active: true, dead: false, ghost: false })
                continue;

            if (surface
                ? IsSurfaceParticipant(player) && Vector2.DistanceSquared(player.Center, NPC.Center) <= SurfaceParticipantRange * SurfaceParticipantRange
                : NightmarePlaceCorruptionGen.IsInsideArena(player.Center))
                return true;
        }
        return false;
    }

    /// <summary>召唤被拒时只提示 100 格检测圈内的玩家，远处不该看到这条。</summary>
    private void NotifySummonBlocked()
    {
        if (Main.dedServ)
            return;

        string text = Language.GetTextValue("Mods.Luxcinder.NightmaresNucleus.SummonBlocked");
        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Player player = Main.player[i];
            if (player is null || !player.active || player.dead)
                continue;
            if (!NightmarePlaceCorruptionGen.IsWithinArenaHalo(player.Center))
                continue;

            CombatText.NewText(player.Hitbox, new Color(235, 210, 255), text, dramatic: true);
        }
    }
}
