using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.NightmaresNucleus.LinkedEntities;

/// <summary>
/// 梦魇花圃的单朵花（V2 设计案 §1 / §9.1-3）：
/// 静止、可受击、可挂火系 DoT，血量按难度 500/750/1000 再叠人数缩放。
/// 规则：火系 DoT 期间受到伤害 ×1.5；免疫中毒/毒液；血降到 1 时不死、无敌 30 秒后回满。
/// 归属由 ai[0] 记录（RottenLair 的 whoAmI）。
/// </summary>
public sealed class NightmareFlower : ModNPC
{
    private const int ClassicLifeMax = 500;
    private const int ExpertLifeMax = 750;
    private const int MasterLifeMax = 1000;
    private const int ReviveTicks = 30 * 60;

    public override string Texture =>
        "Luxcinder/Content/NPCs/Bosses/NightmaresNucleus/LinkedEntities/RottenLair/RottenSpore1";

    private int ParentId => (int)NPC.ai[0];

    private int ReviveTimer
    {
        get => (int)NPC.localAI[0];
        set => NPC.localAI[0] = value;
    }

    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = 1;
    }

    public override void SetDefaults()
    {
        NPC.width = 40;
        NPC.height = 40;
        ApplyStatsForCurrentDifficulty(numPlayers: 1);
        NPC.damage = 0;
        NPC.defense = 4;
        NPC.knockBackResist = 0f;
        NPC.noGravity = true;
        NPC.noTileCollide = true;
        NPC.aiStyle = -1;
        NPC.HitSound = SoundID.NPCHit1;
        NPC.DeathSound = SoundID.NPCDeath1;
        NPC.buffImmune[BuffID.Poisoned] = true;
        NPC.buffImmune[BuffID.Venom] = true;
    }

    public override void ApplyDifficultyAndPlayerScaling(int numPlayers, float balance, float bossAdjustment)
        => ApplyStatsForCurrentDifficulty(numPlayers);

    private void ApplyStatsForCurrentDifficulty(int numPlayers)
    {
        int lifeMax = Main.masterMode ? MasterLifeMax : Main.expertMode ? ExpertLifeMax : ClassicLifeMax;
        float playerMultiplier = 1f + MathHelper.Clamp(numPlayers - 1, 0, 4) * 0.15f;
        NPC.lifeMax = (int)MathF.Round(lifeMax * playerMultiplier);
    }

    public override void AI()
    {
        if (!HasAliveParent())
        {
            NightmaresNucleusGrasp.RetireIfAuthoritative(NPC);
            return;
        }

        NPC.velocity = Vector2.Zero;
        NPC.Opacity = NPC.life <= 1 ? 0.42f : 1f;

        // 血降到 1：不死，无敌，30 秒后回满（b1.0 既定规则）
        if (NPC.life <= 1)
        {
            if (!NPC.dontTakeDamage)
            {
                NPC.dontTakeDamage = true;
                NPC.life = 1;
                NPC.netUpdate = true;
            }

            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                ReviveTimer++;
                if (ReviveTimer >= ReviveTicks)
                {
                    ReviveTimer = 0;
                    NPC.dontTakeDamage = false;
                    NPC.life = NPC.lifeMax;
                    NPC.netUpdate = true;
                }
            }

            return;
        }

        NPC.dontTakeDamage = false;
        ReviveTimer = 0;

        if (!Main.dedServ)
        {
            float pulse = 0.6f + 0.25f * MathF.Sin(Main.GlobalTimeWrappedHourly * 2.4f + NPC.whoAmI);
            Lighting.AddLight(NPC.Center, 0.45f * pulse, 0.12f * pulse, 0.62f * pulse);
        }
    }

    public override bool CheckActive() => false;

    public override bool CheckDead()
    {
        NPC.life = 1;
        NPC.dontTakeDamage = true;
        ReviveTimer = 0;
        NPC.netUpdate = true;
        return false;
    }

    public override void ModifyIncomingHit(ref NPC.HitModifiers modifiers)
    {
        // 火系 DoT（着火了/狱火/诅咒焰/暗影焰）期间受伤 ×1.5
        if (NPC.HasBuff(BuffID.OnFire)
            || NPC.HasBuff(BuffID.OnFire3)
            || NPC.HasBuff(BuffID.CursedInferno)
            || NPC.HasBuff(BuffID.ShadowFlame))
        {
            modifiers.FinalDamage *= 1.5f;
        }
    }

    public override bool? DrawHealthBar(byte hbPosition, ref float scale, ref Vector2 position) => false;

    private bool HasAliveParent()
    {
        if (ParentId < 0 || ParentId >= Main.maxNPCs)
            return false;

        NPC parent = Main.npc[ParentId];
        return parent != null && parent.active && parent.type == ModContent.NPCType<RottenLair>();
    }
}
