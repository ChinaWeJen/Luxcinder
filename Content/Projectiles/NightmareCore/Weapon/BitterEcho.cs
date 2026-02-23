using System.Collections.Generic;
using Luxcinder.Content.Buffs;
using Luxcinder.Core.Renderer;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Spine;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Projectiles.NightmareCore.Weapon
{
    public class BitterEcho : ModProjectile
    {
        private const int drawRadius = 25;
        public override void SetDefaults()
        {
            Projectile.width = 36;
            Projectile.height = 36;
            Projectile.aiStyle = -1;

            Projectile.friendly = true;
            Projectile.hostile = false;
            Projectile.penetrate = -1;
            Projectile.tileCollide = false;
            Projectile.ignoreWater = true;
            Projectile.ownerHitCheck = false;
            Projectile.DamageType = DamageClass.Summon;

            Projectile.usesLocalNPCImmunity = true;
            Projectile.localNPCHitCooldown = 60; // 使整段挥砍期内同一NPC只受击一次

            Projectile.timeLeft = 18;
        }

        public override void AI()
        {
            Projectile.velocity *= 0;
        }

        public override bool PreDraw(ref Color lightColor)
        {
            return false;
        }

    }

    public class EchoTagGlobalNPC : GlobalNPC
    {
        public override bool InstancePerEntity => true;

        private int bitterEchoCooldown;

        public override void PostAI(NPC npc)
        {
            if (bitterEchoCooldown > 0)
            {
                bitterEchoCooldown--;
            }
        }

        public override void OnHitByProjectile(NPC npc, Projectile projectile, NPC.HitInfo hit, int damageDone)
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
            {
                return;
            }

            if (!npc.HasBuff(ModContent.BuffType<EchoTag>()))
            {
                return;
            }

            if (!projectile.friendly || projectile.hostile)
            {
                return;
            }

            int bitterEchoType = ModContent.ProjectileType<BitterEcho>();
            if (projectile.type == bitterEchoType)
            {
                return;
            }

            if (!IsPlayerSummonProjectile(projectile, out Player player))
            {
                return;
            }

            if (bitterEchoCooldown > 0)
            {
                return;
            }

            bitterEchoCooldown = 6;

            Projectile.NewProjectile(
                projectile.GetSource_FromThis(),
                npc.Center,
                Vector2.Zero,
                bitterEchoType,
                15,
                2f,
                player.whoAmI
            );
        }

        private static bool IsPlayerSummonProjectile(Projectile projectile, out Player player)
        {
            player = null;

            if (projectile.owner < 0 || projectile.owner >= Main.maxPlayers)
            {
                return false;
            }

            player = Main.player[projectile.owner];
            if (!player.active)
            {
                return false;
            }

            // “召唤物”通常包含：本体(minion/sentry)以及它们发射的子弹(MinionShot/SentryShot)。
            if (projectile.minion || projectile.sentry)
            {
                return true;
            }

            if (ProjectileID.Sets.MinionShot[projectile.type] || ProjectileID.Sets.SentryShot[projectile.type])
            {
                return true;
            }

            return false;
        }
    }
}