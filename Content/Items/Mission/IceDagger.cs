
using System;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.Audio;
using Microsoft.Xna.Framework;
using Terraria.DataStructures;
using Luxcinder.Content.Projectiles.Mission;
using Luxcinder.Content.Players;
using Luxcinder.Common.Graphics.Particles;

namespace Luxcinder.Content.Items.Mission
{
    public class IceDagger : ModItem
    {
        public override void SetDefaults()
        {
            Item.width = 40;
            Item.height = 40;
            Item.damage = 19;
            Item.knockBack = 4.5f;
            Item.crit = 25;
            Item.DamageType = DamageClass.Melee;
            Item.useStyle = ItemUseStyleID.Shoot;
            Item.useTime = 12;
            Item.useAnimation = 12;
            Item.useTurn = true;
            Item.autoReuse = false;
            Item.noMelee = true;
            Item.noUseGraphic = true;
            Item.rare = ItemRarityID.Blue;
            Item.value = Item.sellPrice(0, 5, 0, 0);
            Item.UseSound = null;

            Item.shoot = ProjectileType<IceDaggerVerticalSwing>();
            Item.shootSpeed = 1f;
        }

        public override bool AltFunctionUse(Player player) => true;

        public override bool CanUseItem(Player player)
        {
            var lp = player.GetModPlayer<LuxcinderPlayer>();
            if (player.altFunctionUse == 2 && lp.IceDaggerThrowCooldown > 0 && !lp.HasActiveIceDaggerThrown())
                return false;
            if (lp.HasActiveIceDaggerThrown() && player.altFunctionUse != 2)
                return false;
            if (lp.HasActiveIceDaggerThrown() && player.altFunctionUse == 2)
            {
                Projectile thrown = Main.projectile[lp.IceDaggerThrownWhoAmI];
                if (thrown.ModProjectile is IceDaggerThrown t)
                {
                    if (!t.IsGrounded)
                        return false;
                    float pulseRange = 30f * 16f * (1f + 0.12f * MathF.Sin(Main.GlobalTimeWrappedHourly * 2.8f));
                    float dist = Vector2.Distance(player.Center, thrown.Center);
                    if (dist > pulseRange)
                        return false;
                }
            }
            return base.CanUseItem(player);
        }

        public override void OnHitNPC(Player player, NPC target, NPC.HitInfo hit, int damageDone)
        {
            if (Main.rand.NextBool(5))
            {
                target.AddBuff(BuffID.Frostburn, 180);
                for (int i = 0; i < 10; i++)
                {
                    Dust.NewDust(target.position, target.width, target.height, DustID.IceTorch, 0f, 0f, 100, default, 1.5f);
                }
                SoundEngine.PlaySound(SoundID.Item28, target.position);
            }
        }

        public override bool Shoot(
            Player player,
            EntitySource_ItemUse_WithAmmo source,
            Vector2 position,
            Vector2 velocity,
            int type,
            int damage,
            float knockback)
        {
            if (Main.myPlayer != player.whoAmI)
                return false;

            var lp = player.GetModPlayer<LuxcinderPlayer>();

            if (player.altFunctionUse == 2)
            {
                if (lp.HasActiveIceDaggerThrown())
                {
                    Projectile thrown = Main.projectile[lp.IceDaggerThrownWhoAmI];
                    bool grounded = thrown.ModProjectile is IceDaggerThrown t && t.IsGrounded;
                    if (!grounded)
                    {
                        return false;
                    }
                    float dist = Vector2.Distance(player.Center, thrown.Center);
                    float pulseRange = 30f * 16f * (1f + 0.12f * MathF.Sin(Main.GlobalTimeWrappedHourly * 2.8f));
                    if (dist <= pulseRange)
                    {
                        Vector2 start = player.Center;
                        Vector2 end = thrown.Center;
                        Vector2 dir = (end - start).SafeNormalize(Vector2.UnitX);
                        int dashFrames = Math.Max(1, (int)Math.Ceiling(dist / 48f));
                        lp.IceDaggerDashEnd = end;
                        lp.IceDaggerDashTime = dashFrames + 2;
                        lp.IceDaggerTeleportIFrame = 12;
                        player.velocity = dir * 48f;
                        thrown.Kill();
                        lp.IceDaggerThrownWhoAmI = -1;
                        DoTear(player, source, start, end, damage, knockback);
                        SoundEngine.PlaySound(SoundID.Item8, player.Center);
                    }
                    return false;
                }
                else
                {
                    if (lp.IceDaggerThrowCooldown > 0)
                        return false;
                    Vector2 aim = Main.MouseWorld - player.MountedCenter;
                    if (aim.LengthSquared() < 0.001f)
                        aim = new Vector2(player.direction, 0f);
                    Vector2 vel = aim.SafeNormalize(Vector2.UnitX) * 12f;
                    int proj = Projectile.NewProjectile(source, player.MountedCenter, vel, ModContent.ProjectileType<IceDaggerThrown>(), damage, knockback, player.whoAmI);
                    if (proj >= 0)
                    {
                        lp.IceDaggerThrownWhoAmI = proj;
                        lp.IceDaggerThrowCooldown = (int)(1.5f * 60f);
                    }
                    return false;
                }
            }

            Vector2 aim2 = Main.MouseWorld - player.MountedCenter;
            if (aim2.LengthSquared() < 0.001f)
                aim2 = new Vector2(player.direction, 0f);

            float baseRot = aim2.ToRotation();
            float lockedDir = player.direction;
            if (MathF.Abs(aim2.X) > 0.1f)
                lockedDir = aim2.X >= 0f ? 1f : -1f;

            player.ChangeDir(lockedDir > 0f ? 1 : -1);
            int durationFrames = Math.Max(1, player.itemAnimationMax);

            int phase = lp.IceDaggerSwing;
            lp.IceDaggerSwing = (lp.IceDaggerSwing + 1) % 3;

            Projectile.NewProjectile(
                source,
                player.MountedCenter,
                Vector2.Zero,
                type,
                damage,
                knockback,
                player.whoAmI,
                baseRot,
                lockedDir * durationFrames,
                phase);

            return false;
        }

        private void DoTear(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 start, Vector2 end, int damage, float knockback)
        {
            Vector2 dir = (end - start).SafeNormalize(Vector2.UnitX);
            float len = Vector2.Distance(start, end);
            foreach (NPC npc in Main.npc)
            {
                if (!npc.active || npc.friendly || npc.dontTakeDamage) continue;
                float c = 0f;
                Rectangle hitbox = npc.Hitbox;
                if (Collision.CheckAABBvLineCollision(hitbox.TopLeft(), hitbox.Size(), start, end, 22f, ref c))
                {
                    NPC.HitInfo hit = new NPC.HitInfo();
                    hit.Damage = 60;
                    hit.Crit = true;
                    hit.Knockback = knockback * 1.2f;
                    hit.HitDirection = dir.X > 0 ? 1 : -1;
                    npc.AddBuff(BuffID.Frostburn, 180);
                    SoundStyle? prevHitSound = npc.HitSound;
                    npc.HitSound = null;
                    npc.StrikeNPC(hit, false, true);
                    npc.HitSound = prevHitSound;
                    player.GetModPlayer<LuxcinderPlayer>().IceDaggerThrowCooldown = 0;
                    SoundEngine.PlaySound(new SoundStyle("Luxcinder/Assets/Sounds/Weapons/IceDaggerCoolOne") with { PitchVariance = 0.1f }, npc.Center);
                    if (Main.netMode != Terraria.ID.NetmodeID.SinglePlayer)
                        NetMessage.SendStrikeNPC(npc, hit);
                    if (Main.netMode != Terraria.ID.NetmodeID.Server)
                        CombatText.NewText(npc.getRect(), new Color(80, 200, 255), 60, true);
                    Projectile.NewProjectile(source, npc.Center, Vector2.Zero, ModContent.ProjectileType<IceDaggerHitStar>(), 0, 0f, player.whoAmI, dir.X, dir.Y);
                }
            }
            Vector2 mid = (start + end) * 0.5f;
            Vector2 perp = dir.RotatedBy(MathHelper.PiOver2);
            Vector2 vel = dir * 0.1f;
            int tear = Projectile.NewProjectile(source, mid, vel, ModContent.ProjectileType<IceDaggerTear>(), 0, 0f, player.whoAmI, start.X, start.Y);
            if (tear >= 0)
            {
                Main.projectile[tear].localAI[0] = end.X;
                Main.projectile[tear].localAI[1] = end.Y;
                Main.projectile[tear].netUpdate = true;
            }
            float diamondWidth = MathHelper.Clamp(len * 0.12f, 6f, 26f) * 0.7f;
            float sideSpread = MathHelper.Clamp(diamondWidth * 0.5f + 6f, 8f, 24f);
            int steps = Math.Max(1, (int)(len / 30f));
            for (int i = 0; i <= steps; i++)
            {
                float side = (i % 2 == 0 ? 1f : -1f) * Main.rand.NextFloat(sideSpread * 0.4f, sideSpread);
                Vector2 pos = Vector2.Lerp(start, end, i / (float)steps) + perp * side + Main.rand.NextVector2Circular(3f, 3f);
                new KiraStar(pos, dir.RotatedByRandom(0.3f) * Main.rand.NextFloat(1f, 3f), Color.Lerp(Color.White, Color.DeepSkyBlue, Main.rand.NextFloat(0.6f, 1f)), 120, 0.18f, 1.0f).Spawn();
                new KiraStar(pos, dir.RotatedByRandom(0.3f) * Main.rand.NextFloat(0.5f, 1.5f), Color.White, 120, 0.12f, 1.0f).Spawn();
            }
            for (int i = 0; i < 3; i++)
            {
                float side = (i == 1 ? 0f : (i == 0 ? 1f : -1f)) * sideSpread * 1.3f;
                Vector2 pos = Vector2.Lerp(start, end, (i + 0.5f) / 3f) + perp * side;
                new CrossGlow(pos, Color.DeepSkyBlue, 120, 0.16f, 1.0f).Spawn();
                new CrossGlow(pos, Color.White, 120, 0.10f, 1.0f).Spawn();
            }
        }

        public override void HoldItem(Player player)
        {
            if (player.statLife <= player.statLifeMax2 / 2)
                Lighting.AddLight(player.Center, 0.5f, 0.7f, 1f);
        }

        public override void MeleeEffects(Player player, Rectangle hitbox)
        {
            if (Main.rand.NextBool(3))
            {
                Dust.NewDust(new Vector2(hitbox.X, hitbox.Y), hitbox.Width, hitbox.Height, DustID.IceTorch);
            }
        }

        public override void AddRecipes()
        {
            //为什么这个东西需要视域之魂？
            CreateRecipe()
                .AddIngredient(ItemID.SoulofSight, 12)
                .AddIngredient(ItemID.IceBlade, 1)
                .AddTile(TileID.MythrilAnvil)
                .Register();
        }
    }
}
