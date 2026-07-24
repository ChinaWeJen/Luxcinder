using System;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.GameContent.ItemDropRules;
using Luxcinder.Content.Items.Mission;
using Luxcinder.Content.Items.BOSS_Booty.NightmareCore;

namespace Luxcinder.Content.NPCs.Bosses.NightmaresNucleus;

public partial class NightmaresNucleus
{
    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = FrameCount;
    }

    public override void SetDefaults()
    {
        NPC.CloneDefaults(NPCID.SkeletronHead);

        NPC.width = FrameWidth;
        NPC.height = FrameHeight;
        NPC.aiStyle = -1;
        NPC.noGravity = true;
        NPC.noTileCollide = true;
        NPC.knockBackResist = 0f;
        NPC.netAlways = true;

        NPC.damage = 28;
        NPC.lifeMax = 11000;

        NPC.HitSound = new SoundStyle("Luxcinder/Assets/Sounds/Custom/NightmareCoreHurt");
        NPC.DeathSound = new SoundStyle("Luxcinder/Assets/Sounds/Custom/NightmareCoreDie");
        Music = MusicLoader.GetMusicSlot(Mod, "Assets/Music/Boss/Blood/FoulAbyssEcho");
    }

    public override void ApplyDifficultyAndPlayerScaling(int numPlayers, float balance, float bossAdjustment)
    {
        if (Main.masterMode)
        {
            NPC.damage = 56;
            NPC.lifeMax = (int)(20000f * (1f + balance * MathF.Log2(Math.Max(1, numPlayers))));
        }
        else if (Main.expertMode)
        {
            NPC.damage = 42;
            NPC.lifeMax = (int)(17500f * (1f + balance * MathF.Log2(Math.Max(1, numPlayers))));
        }
    }

    public override float SpawnChance(NPCSpawnInfo spawnInfo) => 0f;

    public override void ModifyNPCLoot(NPCLoot npcLoot)
    {
        npcLoot.Add(ItemDropRule.Common(ModContent.ItemType<Lostancientpendant>(), chanceDenominator: 1, minimumDropped: 1, maximumDropped: 1));
        npcLoot.Add(ItemDropRule.ByCondition(new Conditions.IsExpert(), ModContent.ItemType<Nightmare>()));
    }
}
