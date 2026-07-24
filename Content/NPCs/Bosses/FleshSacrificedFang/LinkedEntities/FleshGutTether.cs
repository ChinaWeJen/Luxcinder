#nullable enable
using Luxcinder.Content.Buffs;
using Luxcinder.Content.Players;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang.LinkedEntities;

public class FleshGutTether : ModNPC
{
    public override string Texture => "Terraria/Images/Projectile_" + ProjectileID.GoldenShowerFriendly;

    public override void SetStaticDefaults()
    {
        NPCID.Sets.CantTakeLunchMoney[Type] = true;
        NPCID.Sets.DontDoHardmodeScaling[Type] = true;
        NPCID.Sets.ImmuneToAllBuffs[Type] = true;
        NPCID.Sets.NoTownNPCHappiness[Type] = true;
    }

    public override void SetDefaults()
    {
        NPC.width = 32;
        NPC.height = 32;
        NPC.damage = 0;
        NPC.defense = 0;
        NPC.lifeMax = 700;
        NPC.knockBackResist = 0f;
        NPC.noGravity = true;
        NPC.noTileCollide = true;
        NPC.aiStyle = -1;
        NPC.HitSound = SoundID.NPCHit1;
        NPC.DeathSound = SoundID.Item14;
        NPC.value = 0;
    }

    public override bool CheckActive() => false;

    public override bool CanHitPlayer(Player target, ref int cooldownSlot) => false;

    public override void AI()
    {
        int bossIndex = (int)NPC.ai[0];
        int playerIndex = (int)NPC.ai[1];
        float radiusTiles = NPC.ai[2];
        int dotDps = (int)NPC.ai[3];

        if (bossIndex < 0 || bossIndex >= Main.maxNPCs ||
            playerIndex < 0 || playerIndex >= Main.maxPlayers)
        {
            NPC.active = false;
            return;
        }

        NPC boss = Main.npc[bossIndex];
        Player player = Main.player[playerIndex];
        if (!boss.active || !player.active || player.dead)
        {
            NPC.active = false;
            return;
        }

        Vector2 mid = Vector2.Lerp(boss.Center, player.Center, 0.70f);
        NPC.Center = mid;
        NPC.rotation = (player.Center - boss.Center).ToRotation() + MathHelper.PiOver2;
        NPC.alpha = 30;

        player.AddBuff(ModContent.BuffType<FleshGutTethered>(), 2);
        player.GetModPlayer<FleshGutTetheredPlayer>().ApplyFromTether(bossIndex, radiusTiles, dotDps);

        if (Main.rand.NextBool(5))
        {
            Dust d = Dust.NewDustDirect(NPC.position, NPC.width, NPC.height, DustID.Blood);
            d.noGravity = true;
            d.velocity *= 0.2f;
        }
    }
}

