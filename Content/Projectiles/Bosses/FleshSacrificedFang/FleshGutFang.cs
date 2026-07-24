#nullable enable
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang.LinkedEntities;

namespace Luxcinder.Content.Projectiles.Bosses.FleshSacrificedFang;

public class FleshGutFang : ModProjectile
{
    private const int PenetrateCount = 1;
    private const float GravityPerTick = 0.35f;

    public override string Texture => "Terraria/Images/Projectile_" + ProjectileID.BoneGloveProj;

    public override void SetDefaults()
    {
        Projectile.width = 16;
        Projectile.height = 16;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.penetrate = PenetrateCount;
        Projectile.timeLeft = 180;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = false;
        Projectile.extraUpdates = 0;
    }

    public override void AI()
    {
        Projectile.rotation = Projectile.velocity.ToRotation() + MathHelper.PiOver2;

        if (Projectile.numUpdates == 0)
            Projectile.velocity.Y += GravityPerTick;

        if (Main.rand.NextBool(4))
        {
            Dust d = Dust.NewDustDirect(Projectile.position, Projectile.width, Projectile.height, DustID.Blood);
            d.noGravity = true;
            d.velocity *= 0.15f;
        }
    }

    public override void OnHitPlayer(Player target, Player.HurtInfo info)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        int bossIndex = (int)Projectile.ai[0];
        float radiusTiles = Projectile.ai[1];
        int dotDps = (int)Projectile.localAI[0];

        if (bossIndex < 0 || bossIndex >= Main.maxNPCs)
            return;

        int existing = 0;
        int tetherType = ModContent.NPCType<FleshGutTether>();
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (!n.active || n.type != tetherType)
                continue;
            if ((int)n.ai[0] != bossIndex)
                continue;
            existing++;
        }
        if (existing >= 3)
            return;

        int idx = NPC.NewNPC(
            Projectile.GetSource_FromThis(),
            (int)target.Center.X,
            (int)target.Center.Y,
            ModContent.NPCType<FleshGutTether>(),
            0,
            bossIndex,
            target.whoAmI,
            radiusTiles,
            dotDps
        );

        if (idx >= 0 && idx < Main.maxNPCs)
            Main.npc[idx].netUpdate = true;
    }
}
