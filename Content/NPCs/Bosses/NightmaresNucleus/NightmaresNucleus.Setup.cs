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
    private const int ClassicLifeMax = 10000;
    private const int ExpertLifeMax = 12000;
    private const int MasterLifeMax = 15000;
    private const int ClassicDefense = 20;
    private const int ExpertDefense = 20;
    private const int MasterDefense = 20;

    /// <summary>Boss 战音乐槽（FoulAbyssEcho）；朽巢破除前不会播放。</summary>
    internal static int BossMusicSlot { get; private set; } = -1;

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

        if (!Main.dedServ)
            BossMusicSlot = MusicLoader.GetMusicSlot(Mod, "Assets/Music/Boss/NightmaresNucleus/FoulAbyssEcho");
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

        // 朽巢阶段先播场地环境曲，等巢穴破了再由 UpdateBossMusic 切 Boss 战曲。
        Music = -1;
    }

    public override void ApplyDifficultyAndPlayerScaling(int numPlayers, float balance, float bossAdjustment)
    {
        ApplyStatsForCurrentDifficulty(numPlayers);
    }

    private void ApplyStatsForCurrentDifficulty(int numPlayers)
    {
        int lifeMax;
        int defense;

        if (Main.masterMode)
        {
            lifeMax = MasterLifeMax;
            defense = MasterDefense;
        }
        else if (Main.expertMode)
        {
            lifeMax = ExpertLifeMax;
            defense = ExpertDefense;
        }
        else
        {
            lifeMax = ClassicLifeMax;
            defense = ClassicDefense;
        }

        float playerMultiplier = 1f + MathHelper.Clamp(numPlayers - 1, 0, 4) * 0.18f;
        NPC.lifeMax = (int)MathF.Round(lifeMax * playerMultiplier);

        // 碰撞伤害关闭；弹幕/激光等远程攻击仍然正常。
        NPC.defDamage = 0;
        NPC.damage = 0;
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
