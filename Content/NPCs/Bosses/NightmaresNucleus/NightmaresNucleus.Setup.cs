using System;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.GameContent.ItemDropRules;
using Luxcinder.Content.Items.Mission;
using Luxcinder.Content.Items.BOSS_Booty.NightmareCore;

namespace Luxcinder.Content.NPCs.Bosses.NightmaresNucleus;

public partial class NightmaresNucleus
{
    private const int ClassicLifeMax = 12000;
    private const int ExpertLifeMax = 15000;
    private const int MasterLifeMax = 18000;
    private const int ClassicContactDamage = 40;
    private const int ExpertContactDamage = 60;
    private const int MasterContactDamage = 80;
    private const int ClassicDefense = 20;
    private const int ExpertDefense = 20;
    private const int MasterDefense = 20;

    public override void Load()
    {
        if (Main.dedServ)
            return;

        WarmUpTexture(BlinkEyeTexturePath);
        WarmUpTexture(PupilTexturePath);
        WarmUpTexture(WormholePupilTexturePath);
        WarmUpTexture(UnderLayerTexturePath);
        WarmUpTexture(EyeBallTexturePath);
        WarmUpTexture(ReviveEyeTexturePath);
        WarmUpTexture(LaserAttackTexturePath);
        WarmUpTexture("Luxcinder/Content/NPCs/Bosses/NightmaresNucleus/LinkedEntities/DazedGrasp/NucleusDazedGrasp");
        WarmUpTexture("Luxcinder/Content/NPCs/Bosses/NightmaresNucleus/LinkedEntities/DazedGrasp/NucleusDazedGraspBody");
        WarmUpTexture("Luxcinder/Content/NPCs/Bosses/NightmaresNucleus/LinkedEntities/DazedGrasp/NucleusDazedGraspTail");
        WarmUpTexture("Luxcinder/Content/NPCs/Bosses/NightmaresNucleus/LinkedEntities/DecayedCrystal/DecayedCrystalAppears");
    }

    private static void WarmUpTexture(string path)
    {
        ModContent.Request<Texture2D>(path, AssetRequestMode.ImmediateLoad);
    }

    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = FrameCount;
    }

    public override void SetDefaults()
    {
        NPC.CloneDefaults(NPCID.SkeletronHead);

        NPC.width = FrameWidth;
        NPC.height = FrameHeight;
        NPC.scale = 1.5f;   // 本体放大 50%（伤害圈 HitCircle 同步缩放）
        NPC.aiStyle = -1;
        NPC.noGravity = true;
        NPC.noTileCollide = true;
        NPC.knockBackResist = 0f;
        NPC.netAlways = true;
        NPC.dontTakeDamage = false;

        ApplyStatsForCurrentDifficulty(numPlayers: 1);

        NPC.HitSound = NightmaresNucleusSounds.Hit;
        NPC.DeathSound = NightmaresNucleusSounds.Death;
        Music = MusicLoader.GetMusicSlot(Mod, "Assets/Music/Boss/NightmaresNucleus/FoulAbyssEcho");
    }

    public override void ApplyDifficultyAndPlayerScaling(int numPlayers, float balance, float bossAdjustment)
    {
        ApplyStatsForCurrentDifficulty(numPlayers);
    }

    private void ApplyStatsForCurrentDifficulty(int numPlayers)
    {
        int lifeMax;
        int damage;
        int defense;

        if (Main.masterMode)
        {
            lifeMax = MasterLifeMax;
            damage = MasterContactDamage;
            defense = MasterDefense;
        }
        else if (Main.expertMode)
        {
            lifeMax = ExpertLifeMax;
            damage = ExpertContactDamage;
            defense = ExpertDefense;
        }
        else
        {
            lifeMax = ClassicLifeMax;
            damage = ClassicContactDamage;
            defense = ClassicDefense;
        }

        float playerMultiplier = 1f + MathHelper.Clamp(numPlayers - 1, 0, 4) * 0.18f;
        NPC.lifeMax = (int)MathF.Round(lifeMax * playerMultiplier);
        NPC.defDamage = damage;
        NPC.damage = damage;
        NPC.defDefense = defense;
        NPC.defense = defense;
    }

    public override float SpawnChance(NPCSpawnInfo spawnInfo) => 0f;

    public override void ModifyNPCLoot(NPCLoot npcLoot)
    {
        npcLoot.Add(ItemDropRule.Common(ModContent.ItemType<Lostancientpendant>(), chanceDenominator: 1, minimumDropped: 1, maximumDropped: 1));
        npcLoot.Add(ItemDropRule.ByCondition(new Conditions.IsExpert(), ModContent.ItemType<Nightmare>()));
        npcLoot.Add(ItemDropRule.Common(ModContent.ItemType<StinkyEye>(), 20));
    }
}
