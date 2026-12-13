using System;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Common.Graphics;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria.DataStructures;
using Terraria.Audio;
using Terraria.GameContent;
using Luxcinder.Content.Projectiles.Malice;
using Luxcinder.Content.Effects;
using Luxcinder.Common.Graphics.Particles;
using Luxcinder.Core.ParticleSystem;

namespace Luxcinder.Content.Items.Weapons
{
    public class Malice : ModItem
    {
        public const int MaliceCountRequired = 3;
        public const float RecoilForce = 7f;
        public const float RecoilShakeStrength = 6f;
        public const float RecoilShakeRadius = 2000f;
        public const float ReloadParticleSpeed = 19.556f;
        public const int ReloadLingerFrames = 60;
        public const int PostReloadDisableFrames = 8;
        public const int GasDelayFrames = 48;
        public const int GasLifetimeMax = 70;
        public const int GasFadeBuffer = 12;
        public static int GasLockFrames => GasDelayFrames + GasLifetimeMax + GasFadeBuffer;
        public const int HoldAfterFogFrames = 18;
        public const int MalicePoseFrames = GasDelayFrames + HoldAfterFogFrames;
        public const float RaiseAngleDegrees = 12f;
        public const int MaliceChargeFrames = 6;
        public const float StockAnchorX = 0.10f;
        public const float StockAnchorY = 0.62f;

        public const float StockToMuzzleAxialPx = 56f;
        public const float StockToMuzzleVertPx = 6.04f;
        public const float MuzzleLocalX = 180f;
        public const float MuzzleLocalY = 28f;

        public override void SetDefaults()
        {
            Item.DamageType = DamageClass.Ranged;
            Item.useStyle = ItemUseStyleID.Shoot;
            Item.noMelee = true;
            Item.width = 50;
            Item.height = 30;
            Item.scale = 0.35f;
            Item.damage = 60;
            Item.useTime = 60;
            Item.useAnimation = 60;
            Item.knockBack = 2.5f;
            Item.crit = 4;
            Item.value = Item.buyPrice(gold: 5);
            Item.rare = ItemRarityID.Blue;
            Item.UseSound = null;
            Item.autoReuse = true;
            Item.shoot = ModContent.ProjectileType<MaliceMotherBullet>();
            Item.shootSpeed = MaliceMotherBullet.Speed;
            Item.useTurn = false;
        }

        public override Vector2? HoldoutOffset()
        {
            return new Vector2(-35f, 0f);
        }

        public override bool PreDrawInWorld(SpriteBatch spriteBatch, Color lightColor, Color alphaColor, ref float rotation, ref float scale, int whoAmI)
        {
            scale = Item.scale;
            return true;
        }

        public override bool CanUseItem(Player player)
        {
            var mp = player.GetModPlayer<MalicePlayer>();
            if (mp.reloading || mp.postReloadCooldown > 0 || mp.maliceGasLock > 0)
                return false;
            return true;
        }
    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position, Vector2 velocity, int type, int damage, float knockback)
        {
            Vector2 direction = velocity.SafeNormalize(Vector2.UnitX);
            var mp = player.GetModPlayer<MalicePlayer>();

            if (mp.maliceGasLock > 0)
                return false;

            if (mp.NextShotIsMalice)
            {
                if (mp.reloading)
                    return false;

                mp.aimBaseDir = direction;
                mp.aimMuzzleLen = (position - player.Center).Length();
                mp.aimPendingDamage = (int)Math.Round(damage * 3f); // 强化子弹 300% 面板（2026-12-12 DxP）
                mp.aimPendingKnockback = knockback;

                mp.maliceChargeFrames = Malice.MaliceChargeFrames;
                player.SetItemAnimation(MalicePoseFrames + Malice.MaliceChargeFrames);

                return false;
            }

            Projectile mother = Projectile.NewProjectileDirect(source, position, direction * MaliceMotherBullet.Speed,
                ModContent.ProjectileType<MaliceMotherBullet>(), damage, knockback, player.whoAmI);
            mother.localAI[1] = Item.damage;
            SoundEngine.PlaySound(new SoundStyle("Luxcinder/Assets/Sounds/Weapons/Gunfire"), position);

            player.SetItemAnimation(Item.useTime);
            return false;
        }
    }

    public class MalicePlayer : ModPlayer
    {
        public int maliceCount;
        public bool reloading;

        public bool NextShotIsMalice => maliceCount >= Malice.MaliceCountRequired;

        public void TryStartAutoReload(Vector2 enemyPos)
        {
            if (reloading || !NextShotIsMalice)
                return;

            reloading = true;
            SpawnReloadParticles(enemyPos);
        }

        public int postReloadCooldown;
        public int maliceGasDelay;
        public int maliceGasLock;
        public int maliceChargeFrames;
        public bool maliceRaised;
        public float maliceGasLen;

        public Vector2 aimBaseDir;
        public float aimMuzzleLen;
        public int aimPendingDamage;
        public float aimPendingKnockback;
        public Vector2? RaisedMuzzleWorld;

        private void SpawnReloadParticles(Vector2 enemyPos)
        {
            Color bright = new Color(230, 140, 255);
            Color purple = new Color(170, 60, 255);

            for (int i = 0; i < 5; i++)
            {
                Vector2 dir = Main.rand.NextVector2Unit();
                Vector2 pos = enemyPos + dir * Main.rand.NextFloat(0f, 24f);
                Vector2 vel = dir * Main.rand.NextFloat(3f, 7f);
                new ShinyOrbParticle(pos, vel, bright, Main.rand.Next(12, 20), Main.rand.NextFloat(0.35f, 0.6f)).Spawn();
            }

            for (int i = 0; i < 14; i++)
            {
                float scale = Main.rand.NextFloat(0.35f, 0.6f);
                new ReloadFlyParticle(enemyPos, 7f * 16f, Malice.ReloadLingerFrames, Player.whoAmI, purple, Malice.ReloadParticleSpeed, scale).Spawn();
            }
        }
        private void SpawnMuzzleGas(Vector2 muzzle, Vector2 direction)
        {

            Color gasBright = new Color(230, 140, 255);
            Color gasDeep = new Color(170, 60, 255);
            for (int i = 0; i < 18; i++)
            {
                Vector2 coneVel = direction * Main.rand.NextFloat(-1f, 2f) + Main.rand.NextVector2Circular(1f, 1f) * Main.rand.NextFloat(4f, 8f);
                Vector2 gasPos = muzzle + Main.rand.NextVector2Circular(9f, 9f);
                Color gasColor = Main.rand.NextBool() ? gasBright : gasDeep;
                new SmokeParticle(gasPos, coneVel, gasColor, Main.rand.Next(30, 60), Main.rand.NextFloat(0.3f, 0.6f), Main.rand.NextFloat(0.35f, 0.6f), Main.rand.NextFloat(MathHelper.TwoPi), Main.rand.NextBool(), 1f).Spawn();
            }
            new ShinyOrbParticle(muzzle, direction * 2f, new Color(240, 200, 255), 12, 0.8f).Spawn();
        }
        public override void PostUpdateEquips()
        {
            if (Player.whoAmI != Main.myPlayer)
                return;

            if (postReloadCooldown > 0)
                postReloadCooldown--;

            if (maliceChargeFrames > 0)
            {
                maliceChargeFrames--;
                if (maliceChargeFrames == 0)
                {
                    maliceRaised = true;
                    FireMaliceBullet();
                }
            }

            if (maliceGasDelay > 0)
            {
                maliceGasDelay--;
                if (maliceGasDelay == 0)
                {
                    Vector2 aimDir = (Main.MouseWorld - Player.Center).SafeNormalize(Vector2.UnitX);
                    float muzzleLen = Math.Max(maliceGasLen, 48f);
                    Vector2 muzzle = RaisedMuzzle(Player.Center + aimDir * muzzleLen);
                    SpawnMuzzleGas(muzzle, aimDir);
                    SoundEngine.PlaySound(new SoundStyle("Luxcinder/Assets/Sounds/Weapons/Sweeps"), muzzle);
                }
            }
            if (maliceGasLock > 0)
                maliceGasLock--;

            if (maliceRaised && Player.itemAnimation == 0)
            {
                maliceRaised = false;
                RaisedMuzzleWorld = null;
            }

            if (!reloading)
                return;

            int maliceSlot = FindMaliceSlot();
            if (maliceSlot >= 0)
                Player.selectedItem = maliceSlot;

            if (!HasActiveReloadParticles())
            {
                reloading = false;
                postReloadCooldown = Malice.PostReloadDisableFrames;
                SoundEngine.PlaySound(SoundID.Item4);
            }
        }

        internal void FireMaliceBullet()
        {
            Item held = Player.HeldItem;
            if (held.type != ModContent.ItemType<Malice>())
                return;

            Vector2 muzzlePos = RaisedMuzzle(Player.Center + aimBaseDir * Math.Max(aimMuzzleLen, 48f));

            Projectile.NewProjectile(Player.GetSource_ItemUse(held), muzzlePos, aimBaseDir * MaliceBullet.Speed,
                ModContent.ProjectileType<MaliceBullet>(), aimPendingDamage, aimPendingKnockback, Player.whoAmI,
                ai0: held.damage);

            maliceCount = 0;
            maliceGasDelay = Malice.GasDelayFrames;
            maliceGasLock = Malice.GasLockFrames;
            maliceGasLen = aimMuzzleLen;

            if (Player.whoAmI == Main.myPlayer)
                Player.velocity -= aimBaseDir * Malice.RecoilForce;
            ScreenShakeSystem.ShakeAt(Player.Center, Malice.RecoilShakeStrength, Malice.RecoilShakeRadius);

            SoundEngine.PlaySound(new SoundStyle("Luxcinder/Assets/Sounds/Weapons/Gunfire"), muzzlePos);

            new MuzzleSparkBurstParticle(muzzlePos, aimBaseDir, Player, Math.Max(aimMuzzleLen, 48f)).Spawn();
            new ShinyOrbParticle(muzzlePos, aimBaseDir * 1.5f, new Color(250, 210, 255), 10, 0.8f).Spawn();
        }

        public Vector2 RaisedMuzzle(Vector2 muzzle)
        {
            if (!maliceRaised)
                return muzzle;

            Vector2 dir = (muzzle - Player.Center).SafeNormalize(Vector2.UnitX);

            Vector2 axial = dir * Malice.StockToMuzzleAxialPx;
            Vector2 vertDir = dir.RotatedBy(MathHelper.PiOver2 * Player.direction);
            Vector2 lever = axial + vertDir * (-Malice.StockToMuzzleVertPx);
            Vector2 stock = muzzle - lever;
            float ang = -MathHelper.ToRadians(Malice.RaiseAngleDegrees) * Player.direction;
            return stock + lever.RotatedBy(ang);
        }

        public override void TransformDrawData(ref PlayerDrawSet drawInfo)
        {
            if (Player.whoAmI != Main.myPlayer || drawInfo.drawPlayer != Player)
                return;
            if (!maliceRaised || Player.itemAnimation == 0)
                return;

            Texture2D tex = TextureAssets.Item[ModContent.ItemType<Malice>()].Value;
            float raise = MathHelper.ToRadians(Malice.RaiseAngleDegrees);

            for (int i = 0; i < drawInfo.DrawDataCache.Count; i++)
            {
                DrawData d = drawInfo.DrawDataCache[i];
                if (d.texture != tex)
                    continue;

                float rot = d.rotation;
                Rectangle src = d.sourceRect.Value;
                Vector2 stock = new Vector2(
                    (Player.direction == 1 ? Malice.StockAnchorX : 1f - Malice.StockAnchorX) * src.Width,
                    Malice.StockAnchorY * src.Height);

                Vector2 off = (stock - d.origin) * d.scale.X;
                d.rotation = rot - raise * Player.direction;
                d.origin = stock;
                d.position += new Vector2(
                    off.X * (float)Math.Cos(rot) - off.Y * (float)Math.Sin(rot),
                    off.X * (float)Math.Sin(rot) + off.Y * (float)Math.Cos(rot));
                drawInfo.DrawDataCache[i] = d;

                Vector2 muzzleLocal = new Vector2(
                    Player.direction == 1 ? Malice.MuzzleLocalX : src.Width - Malice.MuzzleLocalX,
                    Malice.MuzzleLocalY);
                Vector2 tip = (muzzleLocal - d.origin) * d.scale.X;
                RaisedMuzzleWorld = new Vector2(
                    d.position.X + tip.X * (float)Math.Cos(d.rotation) - tip.Y * (float)Math.Sin(d.rotation),
                    d.position.Y + tip.X * (float)Math.Sin(d.rotation) + tip.Y * (float)Math.Cos(d.rotation));
            }
        }

        private bool HasActiveReloadParticles()
        {
            foreach (BaseParticle particle in BaseParticleManager.ActiveParticlesAdditive)
            {
                if (particle is ReloadFlyParticle)
                    return true;
            }
            return false;
        }

        private int FindMaliceSlot()
        {
            for (int i = 0; i < 10; i++)
            {
                if (Player.inventory[i].type == ModContent.ItemType<Malice>())
                    return i;
            }
            return -1;
        }
    }
}