using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Content.Items.BOSS_Booty.NightmareCore;

namespace Luxcinder.Content.Projectiles
{
    public sealed class StinkyEyeProjectile : ModProjectile
    {
        public override string Texture => "Luxcinder/Content/NPCs/Bosses/NightmaresNucleus/Dead/EyeGore";

        private bool _rmbWasDown;

        public override void SetStaticDefaults()
        {
            Main.projFrames[Type] = 1;
        }

        public override void SetDefaults()
        {
            Projectile.width = 90;
            Projectile.height = 96;
            Projectile.friendly = false;
            Projectile.hostile = false;
            Projectile.penetrate = -1;
            Projectile.timeLeft = 3600;
            Projectile.tileCollide = true;
            Projectile.ignoreWater = true;
            Projectile.netImportant = true;
            Projectile.aiStyle = -1;
        }

        public override void AI()
        {
            if (Projectile.owner >= 0 && Projectile.owner < Main.maxPlayers)
            {
                Player owner = Main.player[Projectile.owner];
                if (owner.active && Projectile.owner == Main.myPlayer)
                {
                    bool rmbDown = Main.mouseRight;
                    bool rmbPressed = rmbDown && !_rmbWasDown;
                    _rmbWasDown = rmbDown;
                    if (rmbPressed && owner.HeldItem.IsAir)
                    {
                        if (Vector2.Distance(owner.Center, Projectile.Center) < 96f && Projectile.Hitbox.Contains(Main.MouseWorld.ToPoint()))
                        {
                            var source = Projectile.GetSource_DropAsItem();
                            owner.QuickSpawnItem(source, ModContent.ItemType<StinkyEye>());
                            Projectile.Kill();
                            return;
                        }
                    }
                }
                else if (Projectile.owner != Main.myPlayer)
                {
                    _rmbWasDown = Main.mouseRight;
                }
            }

            Projectile.ai[0] += 1f;
            if (Projectile.ai[0] >= 20f)
            {
                Projectile.ai[0] = 18f;
                Rectangle hitbox = new((int)Projectile.position.X, (int)Projectile.position.Y, Projectile.width, Projectile.height);
                foreach (Player player in Main.ActivePlayers)
                {
                    if (!player.active || !hitbox.Intersects(player.Hitbox))
                        continue;
                    Projectile.ai[0] = 0f;
                    Projectile.velocity.Y = -4.5f;
                    if (Projectile.velocity.X > 2f)
                        Projectile.velocity.X = 2f;
                    if (Projectile.velocity.X < -2f)
                        Projectile.velocity.X = -2f;
                    Projectile.velocity.X = (Projectile.velocity.X + player.direction * 1.75f) / 2f;
                    Projectile.velocity.X += player.velocity.X * 3f;
                    Projectile.velocity.Y += player.velocity.Y;
                    Projectile.velocity.X = MathHelper.Clamp(Projectile.velocity.X, -6f, 6f);
                    if (Projectile.velocity.Length() > 16f)
                        Projectile.velocity = Projectile.velocity.SafeNormalize(Vector2.Zero) * 16f;
                    Projectile.netUpdate = true;
                    Projectile.ai[1] += 1f;
                    break;
                }
            }
            Projectile.rotation += 0.02f * Projectile.velocity.X;
            if (Projectile.velocity.Y == 0f)
                Projectile.velocity.X *= 0.98f;
            else if (Projectile.wet)
                Projectile.velocity.X *= 0.99f;
            else
                Projectile.velocity.X *= 0.995f;
            if (Projectile.velocity.X > -0.03f && Projectile.velocity.X < 0.03f)
                Projectile.velocity.X = 0f;
            if (Projectile.wet)
            {
                Projectile.ai[1] = 0f;
                if (Projectile.velocity.Y > 0f)
                    Projectile.velocity.Y *= 0.95f;
                Projectile.velocity.Y -= 0.1f;
                if (Projectile.velocity.Y < -4f)
                    Projectile.velocity.Y = -4f;
            }
            else
            {
                Projectile.velocity.Y += 0.1f;
            }
            if (Projectile.velocity.Y > 10f)
                Projectile.velocity.Y = 10f;
        }

        public override bool OnTileCollide(Vector2 oldVelocity)
        {
            if (Projectile.velocity.X != oldVelocity.X)
                Projectile.velocity.X = -oldVelocity.X * 0.6f;
            if (Projectile.velocity.Y != oldVelocity.Y && oldVelocity.Y > 2f)
                Projectile.velocity.Y = -oldVelocity.Y * 0.6f;
            return false;
        }

        public override bool PreDraw(ref Color lightColor)
        {
            Texture2D eyeTex = ModContent.Request<Texture2D>(Texture).Value;
            Texture2D pupilTex = ModContent.Request<Texture2D>("Luxcinder/Content/NPCs/Bosses/NightmaresNucleus/Dead/PupilGore").Value;
            Vector2 pos = Projectile.Center - Main.screenPosition;
            Vector2 eyeOrigin = new(94.5f, 189.5f);
            Vector2 pupilOrigin = new(94.5f, 189.5f);
            Color drawColor = Projectile.GetAlpha(lightColor);
            Main.EntitySpriteDraw(eyeTex, pos, null, drawColor, Projectile.rotation, eyeOrigin, Projectile.scale, SpriteEffects.None, 0);
            Main.EntitySpriteDraw(pupilTex, pos, null, drawColor, Projectile.rotation, pupilOrigin, Projectile.scale * 0.92f, SpriteEffects.None, 0);
            return false;
        }
    }
}
