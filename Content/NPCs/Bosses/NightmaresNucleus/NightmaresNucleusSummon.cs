using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Common;

namespace Luxcinder.Content.NPCs.Bosses.NightmaresNucleus;

public sealed class NightmaresNucleusSummon : ModNPC
{
    private const float NaturalSpawnChance = 0.02f;
    private const float BossSpawnOffsetY = 450f;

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

        return NaturalSpawnChance;
    }

    public override void OnKill()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        int bossType = ModContent.NPCType<NightmaresNucleus>();
        if (NPC.AnyNPCs(bossType))
            return;

        Vector2 spawnPosition = NPC.Center - new Vector2(0f, BossSpawnOffsetY);
        NPC boss = NPC.NewNPCDirect(
            NPC.GetSource_Death(),
            (int)spawnPosition.X,
            (int)spawnPosition.Y,
            bossType);
        boss.Center = spawnPosition;
        boss.TargetClosest(faceTarget: false);
        boss.netUpdate = true;
    }
}
