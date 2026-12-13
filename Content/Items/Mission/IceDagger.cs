using Luxcinder.Common.Graphics.Vfx;

using System;
using System.Collections.Generic;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.Audio;
using Microsoft.Xna.Framework;
using Terraria.DataStructures;
using Terraria.UI.Chat;
using Luxcinder.Content.Projectiles.Mission;
using Luxcinder.Content.Players;
using Luxcinder.Content.Rarities;
using Luxcinder.Assets.Register;
using Luxcinder.Common.Graphics;
using Luxcinder.Common.Graphics.Particles;
using ReLogic.Content;
using Luxcinder.Content.Effects;

namespace Luxcinder.Content.Items.Mission
{
    public class IceDagger : ModItem
    {
        /// <summary>右键传送时沿刀路结算的固定伤害（必暴）。肉后加强：60 → 150。</summary>
        private const int TearDamage = 150;

        public override void SetDefaults()
        {
            Item.width = 40;
            Item.height = 40;
            // 2026-12-12 DxP：定位在肉后，基础面板 19 → 56；暴击 25% → 30%；击退 4.5 → 6
            // 目标 DPS 400~600（肉后）：一轮 10+10+36 帧 = 两段斩击 + 一发冰锥，
            // 56×1.75×1.3 ≈ 127/段、冰锥 56×1.25 = 70 ⇒ 裸装约 348 DPS，吃 +30~70% 近战加成后落在区间内
            Item.damage = 56;
            Item.knockBack = 6f;
            Item.crit = 30;
            Item.DamageType = DamageClass.Melee;
            Item.useStyle = ItemUseStyleID.Shoot;
            Item.useTime = 10;
            Item.useAnimation = 10;
            Item.useTurn = true;
            Item.autoReuse = false;
            Item.noMelee = true;
            Item.noUseGraphic = true;
            Item.rare = ModContent.RarityType<FrozenRarity>();
            Item.value = Item.sellPrice(0, 5, 0, 0);
            Item.UseSound = null;

            Item.shoot = ProjectileType<IceDaggerVerticalSwing>();
            Item.shootSpeed = 1f;
        }

        public override bool AltFunctionUse(Player player) => true;

        public override bool CanUseItem(Player player)
        {
            var lp = player.GetModPlayer<LuxcinderPlayer>();
            lp.IceDaggerInspecting = false;
            if (player.altFunctionUse == 2 && lp.IceDaggerThrowCooldown > 0 && !lp.HasActiveIceDaggerThrown())
                return false;
            if (lp.HasActiveIceDaggerThrown() && player.altFunctionUse != 2)
                return false;
            if (lp.HasActiveIceDaggerThrown() && player.altFunctionUse == 2)
            {
                Projectile thrown = Main.projectile[lp.IceDaggerThrownWhoAmI];
                if (thrown.ModProjectile is IceDaggerThrown t)
                {
                    if (!t.IsStuck)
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
            if (Main.rand.NextBool(3))
            {
                target.AddBuff(BuffID.Frostburn, 300);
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
                    var thrown = Main.projectile[lp.IceDaggerThrownWhoAmI];
                    if (thrown.ModProjectile is not IceDaggerThrown t || !t.IsStuck)
                        return false;
                    float dist = Vector2.Distance(player.Center, thrown.Center);
                    float pulseRange = 30f * 16f * (1f + 0.12f * MathF.Sin(Main.GlobalTimeWrappedHourly * 2.8f));
                    if (dist <= pulseRange)
                    {
                        var start = player.Center;
                        var end = thrown.Center; // 落点：刀柄（贴在敌人表面）
                        var dir = (end - start).SafeNormalize(Vector2.UnitX);
                        var wallEnd = GetWallClippedEnd(start, dir, dist);

                        // 撕裂命中线：插在敌人身上时一直打到敌人体内（刀柄在敌人表面，只到刀柄的线穿不进碰撞箱）
                        var tearEnd = t.StuckNPC is { active: true } stuckNpc ? stuckNpc.Center : wallEnd;

                        lp.IceDaggerDashEnd = wallEnd;
                        lp.IceDaggerDashTime = 1;
                        thrown.Kill();
                        lp.IceDaggerThrownWhoAmI = -1;
                        SpawnTeleportFx(player, source, start, wallEnd);
                        DoTear(player, source, start, tearEnd, damage, knockback);
                        SoundEngine.PlaySound(SoundID.Item8, player.Center);
                    }
                    return false;
                }
                else
                {
                    if (lp.IceDaggerThrowCooldown > 0)
                        return false;
                    var aim = Main.MouseWorld - player.MountedCenter;
                    if (aim.LengthSquared() < 0.001f)
                        aim = new Vector2(player.direction, 0f);
                    var vel = aim.SafeNormalize(Vector2.UnitX) * 16f;
                    int proj = Projectile.NewProjectile(source, player.MountedCenter, vel, ModContent.ProjectileType<IceDaggerThrown>(), damage, knockback, player.whoAmI);
                    if (proj >= 0)
                    {
                        lp.IceDaggerThrownWhoAmI = proj;
                        lp.IceDaggerThrowCooldown = (int)(1.0f * 60f);
                    }
                    return false;
                }
            }

            var aim2 = Main.MouseWorld - player.MountedCenter;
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

        private void SpawnTeleportFx(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 start, Vector2 end)
        {
            Projectile.NewProjectile(source, start.X, start.Y, 0f, 0f, ModContent.ProjectileType<IceRiftPortalFx>(), 0, 0f, player.whoAmI, 1f, 0f, 0f);
            Projectile.NewProjectile(source, start.X, start.Y, 0f, 0f, ModContent.ProjectileType<IceRiftPortalFx>(), 0, 0f, player.whoAmI, 1f, 1f, 0f);
            Projectile.NewProjectile(source, end.X, end.Y, 0f, 0f, ModContent.ProjectileType<IceRiftPortalFx>(), 0, 0f, player.whoAmI, 0f, 0f, 0f);
            Projectile.NewProjectile(source, end.X, end.Y, 0f, 0f, ModContent.ProjectileType<IceRiftPortalFx>(), 0, 0f, player.whoAmI, 0f, 1f, 0f);

            ScreenShakeSystem.ShakeAt(end, 3f, 420f);
        }

        private void DoTear(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 start, Vector2 end, int damage, float knockback)
        {
            var dir = (end - start).SafeNormalize(Vector2.UnitX);
            float len = Vector2.Distance(start, end);
            end = GetWallClippedEnd(start, dir, len);
            len = Math.Min(len, Vector2.Distance(start, end));
            foreach (NPC npc in Main.npc)
            {
                if (!npc.active || npc.friendly || npc.dontTakeDamage) continue;
                float c = 0f;
                Rectangle hitbox = npc.Hitbox;
                if (Collision.CheckAABBvLineCollision(hitbox.TopLeft(), hitbox.Size(), start, end, 22f, ref c))
                {
                    var hit = new NPC.HitInfo();
                    hit.Damage = TearDamage;
                    hit.Crit = true;
                    // 训练假人（NPC 只是判定箱，贴图挂在 tile entity 上）：150 点伤害会触发原版
                    // 「damage*10 > lifeMax」的强击退、绕过 knockBackResist 把判定箱撞飞 ⇒ 看起来像碰撞箱掉出来。
                    // 击退免疫的目标（含假人）一律不给击退。
                    hit.Knockback = npc.knockBackResist > 0f && npc.type != NPCID.TargetDummy ? knockback * 1.2f : 0f;
                    hit.HitDirection = dir.X > 0 ? 1 : -1;
                    npc.AddBuff(BuffID.Frostburn, 300);
                    SoundStyle? prevHitSound = npc.HitSound;
                    npc.HitSound = null;
                    npc.StrikeNPC(hit, false, true);
                    npc.HitSound = prevHitSound;
                    player.GetModPlayer<LuxcinderPlayer>().IceDaggerThrowCooldown = 0;
                    player.GetModPlayer<LuxcinderPlayer>().IceDaggerSwing = 0;
                    SoundEngine.PlaySound(new SoundStyle("Luxcinder/Assets/Sounds/Weapons/IceDaggerCoolOne") with { PitchVariance = 0.1f }, npc.Center);
                    if (Main.netMode != Terraria.ID.NetmodeID.SinglePlayer)
                        NetMessage.SendStrikeNPC(npc, hit);
                    if (Main.netMode != Terraria.ID.NetmodeID.Server)
                        CombatText.NewText(npc.getRect(), new Color(80, 200, 255), TearDamage, true);
                    Projectile.NewProjectile(source, npc.Center, Vector2.Zero, ModContent.ProjectileType<IceDaggerHitStar>(), 0, 0f, player.whoAmI, dir.X, dir.Y);
                }
            }
            var mid = (start + end) * 0.5f;
            var perp = dir.RotatedBy(MathHelper.PiOver2);
            var vel = dir * 0.1f;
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
                var pos = Vector2.Lerp(start, end, i / (float)steps) + perp * side + Main.rand.NextVector2Circular(3f, 3f);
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

        private static Vector2 GetWallClippedEnd(Vector2 start, Vector2 dir, float len)
        {
            const float Step = 8f;
            float traveled = 0f;
            while (traveled < len)
            {
                traveled += Step;
                if (Collision.SolidCollision(start + dir * traveled - new Vector2(6f), 12, 12))
                    return start + dir * MathF.Max(0f, traveled - Step);
            }
            return start + dir * len;
        }

        public override void HoldItem(Player player)
        {
            if (player.statLife <= player.statLifeMax2 / 2)
                Lighting.AddLight(player.Center, 0.5f, 0.7f, 1f);

            var lp = player.GetModPlayer<LuxcinderPlayer>();
            if (lp.IceDaggerInspecting)
            {
                float angle = lp.IceDaggerInspectAngle;
                Lighting.AddLight(lp.GetInspectHandPosition(), 0.45f, 0.65f, 0.95f);
            }
        }

        public override bool ModifyItemDraw(ref PlayerDrawSet drawInfo, ref DrawData drawData, ref DrawData? coloredDrawData, ref DrawData? glowmaskDrawData)
        {
            var lp = drawInfo.drawPlayer.GetModPlayer<LuxcinderPlayer>();
            if (lp.IceDaggerInspecting)
                return false;
            return true;
        }

        private static Texture2D _frozenDropTex;
        private static Asset<Texture2D> _frozenNoiseAsset;
        private static bool _frostDiagLogged;


        public override bool PreDrawTooltipLine(DrawableTooltipLine line, ref int yOffset)
        {
            if (!_frostDiagLogged && line.Text.Contains("冰之吻"))
            {
                _frostDiagLogged = true;
                Mod.Logger.Warn($"[FrozenName] entry text='{line.Text}' disp='{Lang.GetItemNameValue(Item.type)}' affix='{Item.AffixName()}' fxNull={LuxShader.FrozenRarity is null}");
            }
            string displayName = Lang.GetItemNameValue(Item.type);
            bool isName = line.Text == displayName || line.Text == Item.AffixName();
            if (!isName)
                return true;

            Effect effect = LuxShader.FrozenRarity;
            if (effect is { IsDisposed: false })
            {
                Vector2 pos = new Vector2(line.X, line.Y);
                Vector2 textSize = line.Font.MeasureString(line.Text);
                float time = Main.GlobalTimeWrappedHourly;


                Matrix projection = Matrix.CreateOrthographicOffCenter(0f, Main.screenWidth, Main.screenHeight, 0f, 0f, 1f);
                if (_frozenNoiseAsset is null)
                    _frozenNoiseAsset = ModContent.Request<Texture2D>("Luxcinder/Assets/Textures/SoftNoise", AssetRequestMode.ImmediateLoad);
                if (!VfxMaterials.TryConfigureText(effect,new TextFieldMaterial(pos,textSize),projection,time)) return true;

                SpriteBatch sb = Main.spriteBatch;
                sb.End();
                if (_glowFlareTex is null)
                    _glowFlareTex = TextureCache.Get("Luxcinder/Assets/Textures/Particles/Particle_FusableBall");
                Vector2 haloCenter = pos + textSize * 0.5f;
                haloCenter.Y -= 5f;
                float pulse = 1f + MathF.Sin(time * 3f) * 0.08f;
                Vector2 haloScale = new Vector2(textSize.X * 1.5f * pulse / _glowFlareTex.Width, textSize.Y * 1.5f * pulse / _glowFlareTex.Height);
                sb.Begin(SpriteSortMode.Deferred, BlendState.Additive, SamplerState.LinearClamp, DepthStencilState.None, Main.Rasterizer, null, Main.UIScaleMatrix);
                sb.Draw(_glowFlareTex, haloCenter, null, new Color(60, 160, 255) * 0.55f, 0f, _glowFlareTex.Size() * 0.5f, haloScale, SpriteEffects.None, 0f);
                Vector2 innerScale = new Vector2(textSize.X * 1.3f * pulse / _glowFlareTex.Width, textSize.Y * 1.1f * pulse / _glowFlareTex.Height);
                sb.Draw(_glowFlareTex, haloCenter, null, new Color(100, 200, 255) * 0.45f, 0f, _glowFlareTex.Size() * 0.5f, innerScale, SpriteEffects.None, 0f);

                DrawFrostMist(sb, pos, textSize, time, projection);
                sb.End();
                sb.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, SamplerState.LinearClamp, DepthStencilState.None, Main.Rasterizer, null, projection);
                effect.CurrentTechnique.Passes[0].Apply();
                Main.instance.GraphicsDevice.Textures[1] = _frozenNoiseAsset.Value;
                Main.instance.GraphicsDevice.SamplerStates[1] = SamplerState.LinearWrap;
                TooltipNameFX.DrawNeonOutline(sb, line, pos, new Color(30, 175, 255), 2f);
                effect.CurrentTechnique.Passes[0].Apply();
                Main.instance.GraphicsDevice.Textures[1] = _frozenNoiseAsset.Value;
                TooltipNameFX.DrawFace(sb, line, pos);
                DrawNameSideSparkles(sb, pos, textSize, time);
                DrawFrozenDrips(sb, pos, textSize, time);
                sb.End();
                sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState, DepthStencilState.None, Main.Rasterizer, null, Main.UIScaleMatrix);
                return false;
            }

            return true;
        }

        private static void DrawFrozenDrips(SpriteBatch sb, Vector2 textMin, Vector2 textSize, float time)
        {
            if (_frozenDropTex is null)
                _frozenDropTex = TextureCache.Get("Luxcinder/Assets/Textures/Particles/Particle_ShinyOrb");

            const float Period = 2.6f;
            float[] fracs = { 0.22f, 0.48f, 0.74f };
            float topY = textMin.Y + 2f;
            float baseY = textMin.Y + textSize.Y - 2f;
            float slideH = Math.Max(8f, baseY - topY);
            Vector2 origin = _frozenDropTex.Size() * 0.5f;
            for (int i = 0; i < fracs.Length; i++)
            {
                float t = (time + i * (Period / 3f)) % Period;
                float x = textMin.X + textSize.X * fracs[i] + MathF.Sin(time * 1.7f + i * 2.1f) * 1.5f;
                if (t < 1.6f)
                {
                    float k = t / 1.6f;
                    float y = topY + slideH * k * k;
                    float streakH = Math.Max(2f, y - topY);
                    sb.Draw(_frozenDropTex, new Vector2(x, topY + streakH * 0.5f), null, new Color(140, 200, 255) * 0.22f, 0f, origin, new Vector2(0.05f, streakH / _frozenDropTex.Height), SpriteEffects.None, 0f);
                    float s = MathHelper.Lerp(0.10f, 0.17f, k);
                    sb.Draw(_frozenDropTex, new Vector2(x, y), null, new Color(150, 210, 255) * 0.85f, 0f, origin, s, SpriteEffects.None, 0f);
                    sb.Draw(_frozenDropTex, new Vector2(x, y), null, Color.White * 0.8f, 0f, origin, s * 0.45f, SpriteEffects.None, 0f);
                }
                else
                {
                    float f = t - 1.6f;
                    float dy = 480f * f * f;
                    float fade = MathHelper.Clamp(1f - (f - 0.5f) / 0.5f, 0f, 1f);
                    Vector2 sc = new Vector2(0.15f, 0.20f + f * 0.6f);
                    sb.Draw(_frozenDropTex, new Vector2(x, baseY + dy), null, new Color(150, 210, 255) * (0.8f * fade), 0f, origin, sc, SpriteEffects.None, 0f);
                    sb.Draw(_frozenDropTex, new Vector2(x, baseY + dy), null, Color.White * (0.7f * fade), 0f, origin, sc * 0.45f, SpriteEffects.None, 0f);
                }
            }
        }



        private static Texture2D _frostMistTex;

        private static void DrawFrostMist(SpriteBatch sb, Vector2 textMin, Vector2 textSize, float time, Matrix projection)
        {
            if (_frostMistTex is null || _frostMistTex.IsDisposed)
                _frostMistTex = ProceduralNoises.TooltipMistStreak;
            if (_frostMistTex is null || _frostMistTex.IsDisposed)
                return;
            float breath = 0.5f - 0.5f * MathF.Cos(time / 4f * MathHelper.TwoPi);
            float alpha = 0.9f + 0.3f * breath;
            float span = textSize.X * 1.4f;
            Vector2 origin = _frostMistTex.Size() * 0.5f;
            float ww = span * 0.6f;
            Vector2 sc = new Vector2(ww / _frostMistTex.Width, textSize.Y * 0.7f / _frostMistTex.Height);
            for (int i = 0; i < 5; i++)
            {
                float x = textMin.X + ((time * 28f + i * (span / 5f)) % span);
                float y = textMin.Y + textSize.Y * 0.5f + MathF.Sin(time * 0.9f + i * 2.4f) * 2f;
                float edgeX = MathHelper.Clamp((x - textMin.X) / 12f, 0f, 1f) * MathHelper.Clamp(((textMin.X + span) - x) / 12f, 0f, 1f);
                float edgeY = MathF.Pow(MathF.Sin(MathHelper.Pi * MathHelper.Clamp((y - textMin.Y) / textSize.Y, 0f, 1f)), 0.5f);
                SpriteEffects fx = (i % 2 == 1) ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
                sb.Draw(_frostMistTex, new Vector2(x, y), null, new Color(140, 190, 255) * (alpha * edgeX * edgeY), 0f, origin, sc, fx, 0f);
            }


        }

        private static Texture2D _sideSparkStarTex;

        private static void DrawNameSideSparkles(SpriteBatch sb, Vector2 textMin, Vector2 textSize, float time)
        {
            if (_sideSparkStarTex is null)
                _sideSparkStarTex = TextureCache.Get("Luxcinder/Assets/Textures/Particles/Particle_KiraStar");
            float cy = textMin.Y + textSize.Y * 0.5f;
            for (int i = 0; i < 4; i++)
            {
                bool left = i < 2;
                int k = left ? i : i - 2;
                float t = ((time + i * 0.8f) % 3.2f) / 3.2f;
                float life = MathHelper.Clamp(t / 0.22f, 0f, 1f) * (1f - MathHelper.Clamp((t - 0.68f) / 0.32f, 0f, 1f));
                float x = left ? textMin.X - 8f - k * 12f : textMin.X + textSize.X + 8f + k * 12f;
                float y = cy + MathF.Sin(time * 1.3f + i * 2.1f) * 1.5f + (k == 0 ? -3f : 3f);
                float sc = 0.12f * (0.7f + 0.5f * life);
                sb.Draw(_sideSparkStarTex, new Vector2(x, y), null, new Color(150, 210, 255) * (0.9f * life), time * 0.4f + i, _sideSparkStarTex.Size() * 0.5f, sc, SpriteEffects.None, 0f);
            }
        }





        private static float Deterministic01(int seed)
        {
            uint v = unchecked((uint)(seed * 747796405 + 2891336453));
            v = ((v >> (int)(v >> 28) + 4) ^ v) * 277803737u;
            v = (v >> 22) ^ v;
            return (v & 0x00FFFFFFu) / 16777215f;
        }





        private static Texture2D _glowFlareTex;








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
