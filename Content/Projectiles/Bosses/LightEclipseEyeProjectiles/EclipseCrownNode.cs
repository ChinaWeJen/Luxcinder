using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using LightEclipseEyeBoss = Luxcinder.Content.NPCs.Bosses.LightEclipseEye.LightEclipseEye;

namespace Luxcinder.Content.Projectiles.Bosses.LightEclipseEyeProjectiles
{
    public sealed class EclipseCrownNode : ModProjectile
    {
        private const float OrbitRadius = 185f;
        private const int Lifetime = 170;
        private float orbitDirection = 1f;

        private int Variant => (int)Projectile.ai[0];
        private int ParentIndex => (int)Projectile.ai[1] - 1;
        private int Age => (int)Projectile.localAI[0];

        public override string Texture => "Luxcinder/Content/Projectiles/LightEclipseEye/LightEclipseBolt";

        public override void SetDefaults()
        {
            Projectile.width = 34;
            Projectile.height = 34;
            Projectile.hostile = true;
            Projectile.tileCollide = false;
            Projectile.ignoreWater = true;
            Projectile.penetrate = -1;
            Projectile.timeLeft = Lifetime;
        }

        public override bool? CanDamage() => false;
        public override bool ShouldUpdatePosition() => false;

        public void SetOrbitDirection(float direction)
        {
            orbitDirection = direction < 0f ? -1f : 1f;
            Projectile.netUpdate = true;
        }

        public override void SendExtraAI(BinaryWriter writer)
        {
            writer.Write(orbitDirection);
            writer.Write(Projectile.localAI[0]);
        }

        public override void ReceiveExtraAI(BinaryReader reader)
        {
            orbitDirection = reader.ReadSingle() < 0f ? -1f : 1f;
            Projectile.localAI[0] = System.Math.Clamp(reader.ReadSingle(), 0f, Lifetime);
        }

        public override void AI()
        {
            if (!TryGetParent(out NPC parent))
            {
                Projectile.Kill();
                return;
            }

            float angle = Projectile.ai[2] + Age * 0.025f * orbitDirection;
            Vector2 radial = angle.ToRotationVector2();
            Projectile.Center = parent.Center + radial * OrbitRadius;
            Projectile.rotation = angle + MathHelper.PiOver2;
            Projectile.localAI[0]++;

            Color light = Variant == EclipseEnergyBolt.GoldVariant ? new Color(255, 185, 35) : new Color(145, 45, 255);
            Lighting.AddLight(Projectile.Center, light.ToVector3() * 0.75f);

            if (Age > 25 && Age % 42 == 0 && Main.netMode != NetmodeID.MultiplayerClient)
            {
                Vector2 outward = radial * 10f;
                Projectile.NewProjectile(Projectile.GetSource_FromAI(), Projectile.Center, outward,
                    ModContent.ProjectileType<EclipseEnergyBolt>(), Projectile.damage, 0f, Main.myPlayer,
                    Variant, Projectile.ai[1]);

                if (parent.HasValidTarget)
                {
                    Player player = Main.player[parent.target];
                    Vector2 aimed = (player.Center - Projectile.Center).SafeNormalize(Vector2.UnitY) * 9f;
                    Projectile.NewProjectile(Projectile.GetSource_FromAI(), Projectile.Center, aimed,
                        ModContent.ProjectileType<EclipseEnergyBolt>(), Projectile.damage, 0f, Main.myPlayer,
                        1 - Variant, Projectile.ai[1]);
                }
            }
        }

        public override bool PreDraw(ref Color lightColor)
        {
            Texture2D texture = TextureAssets.Projectile[Type].Value;
            Color color = Variant == EclipseEnergyBolt.GoldVariant
                ? new Color(255, 190, 45, 0)
                : new Color(145, 45, 255, 0);
            float scale = 2.5f + 0.25f * (float)System.Math.Sin(Age * 0.25f);
            Vector2 position = Projectile.Center - Main.screenPosition;
            Main.EntitySpriteDraw(texture, position, null, color * 0.65f, Projectile.rotation, texture.Size() * 0.5f, scale * 1.7f, SpriteEffects.None);
            Main.EntitySpriteDraw(texture, position, null, Color.White, Projectile.rotation, texture.Size() * 0.5f, scale * 0.55f, SpriteEffects.None);
            return false;
        }

        private bool TryGetParent(out NPC parent)
        {
            if ((uint)ParentIndex >= Main.maxNPCs)
            {
                parent = null;
                return false;
            }

            parent = Main.npc[ParentIndex];
            return parent.active && parent.type == ModContent.NPCType<LightEclipseEyeBoss>();
        }
    }
}
