using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.Audio;
using Terraria.UI.Chat;
using Luxcinder.Content.Projectiles.Mission;
using Luxcinder.Content.Rarities;

namespace Luxcinder.Content.Items.Mission
{
    /// <summary>
    /// 源灵之弓 - 蓄力引灵成箭（Mission 系列，金白圣光元素）。
    /// 设计稿：plans/SourceSpiritBow_Plan.md
    /// </summary>
    public class SourceSpiritBow : ModItem
    {
        public override void SetDefaults()
        {
            Item.width = 30;
            Item.height = 54;
            Item.scale = 1.1f;

            Item.useStyle = ItemUseStyleID.Shoot;
            Item.useTime = 28;
            Item.useAnimation = 28;
            Item.autoReuse = true;

            Item.DamageType = DamageClass.Ranged;
            Item.damage = 14;
            Item.knockBack = 2f;
            Item.crit = 4;

            Item.rare = ModContent.RarityType<SourceSpiritRarity>();
            Item.value = Item.sellPrice(0, 0, 50, 0);

            Item.useAmmo = AmmoID.None; // 自产
            Item.channel = true;
            Item.shoot = ModContent.ProjectileType<SourceSpiritCharge>();
            Item.shootSpeed = 7.5f;     // 仅作参考值；实际箭速在蓄力弹幕释放时按蓄力算

            Item.noMelee = true;
        }

        public override bool AltFunctionUse(Player player)
        {
            // 启用右键
            return true;
        }

        public override bool CanUseItem(Player player)
        {
            // 同一时间只允许一支手持弹幕（连射/蓄力共用同一个弹幕类型）
            return player.ownedProjectileCounts[ModContent.ProjectileType<SourceSpiritCharge>()] == 0;
        }

        public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position, Vector2 velocity, int type, int damage, float knockback)
        {
            // 模式：0 = 左键连射，1 = 右键蓄力（手持弹幕用 ai[0] 读）
            int mode = player.altFunctionUse == 2 ? 1 : 0;
            Vector2 dir = velocity.SafeNormalize(new Vector2(player.direction, 0f));

            Projectile.NewProjectile(source, position, dir * 26f,
                ModContent.ProjectileType<SourceSpiritCharge>(),
                damage, knockback, player.whoAmI, ai0: mode);

            return false; // 已手动生成手持弹幕
        }

        /// <summary>
        /// 这里传出去的 <paramref name="damage"/> 就是手持弹幕 SourceSpiritCharge
        /// 的 Projectile.damage —— 也就是"拉弓那一刻"的基准伤害。弓本体只负责给基准值，
        /// "蓄力越久越强"的倍率由 SourceSpiritCharge.ReleaseSpiritArrow 在松手时乘上
        /// （1x → 2.5x 伤害、5 → 8 弹速），所以此处保持基础伤害即可，不要在这里乘档位，
        /// 否则会变成"拉满一次乘两次"。
        /// 旧版"20% 概率发射灵箭"已被蓄力机制取代，不要捡回来。
        /// </summary>
        public override void ModifyShootStats(Player player, ref Vector2 position, ref Vector2 velocity, ref int type, ref int damage, ref float knockback)
        {
            SoundEngine.PlaySound(SoundID.Item5 with { Pitch = 0.3f }, player.Center);
        }

        public override Vector2? HoldoutOffset()
        {
            return new Vector2(-2, 0);
        }
        public override bool PreDrawTooltipLine(DrawableTooltipLine line, ref int yOffset)
        {
            bool isName = line.Text == Lang.GetItemNameValue(Item.type) || line.Text == Item.AffixName();
            if (!isName)
                return true;

            Vector2 pos = new Vector2(line.X, line.Y);
            Vector2 textSize = line.Font.MeasureString(line.Text);
            float time = Main.GlobalTimeWrappedHourly;

            SpriteBatch sb = Main.spriteBatch;
            sb.End();

            // 光晕
            sb.Begin(SpriteSortMode.Deferred, BlendState.Additive, SamplerState.LinearClamp, DepthStencilState.None, Main.Rasterizer, null, Main.UIScaleMatrix);
            DrawGoldHalo(sb, pos, textSize, time);
            //  上升光尘 
            DrawRisingGoldDust(sb, pos, textSize, time);
            sb.End();

            // tt 金边 + 暖白面 
            sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, DepthStencilState.None, Main.Rasterizer, null, Main.UIScaleMatrix);
            SourceSpiritRarity.DrawGoldOutline(sb, line, pos, new Color(255, 205, 110) * 0.85f, 2f);
            SourceSpiritRarity.DrawGoldFace(sb, line, pos);
            sb.End();

            // 还原成 tML 预期的 UI 批次状态
            sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState, DepthStencilState.None, Main.Rasterizer, null, Main.UIScaleMatrix);

            return false;
        }

        private static Texture2D _haloTex;
        private static Texture2D _dustTex;

        private static void DrawGoldHalo(SpriteBatch sb, Vector2 textMin, Vector2 textSize, float time)
        {
            if (_haloTex is null || _haloTex.IsDisposed)
                _haloTex = ModContent.Request<Texture2D>("Luxcinder/Assets/Textures/Particles/Particle_FusableBall").Value;

            float pulse = 1f + MathF.Sin(time * 3f) * 0.08f;
            Vector2 center = textMin + textSize * 0.5f;
            center.Y -= 5f;
            Vector2 origin = _haloTex.Size() * 0.5f;

            Vector2 outer = new(
                textSize.X * 1.5f * pulse / _haloTex.Width,
                textSize.Y * 1.5f * pulse / _haloTex.Height);
            sb.Draw(_haloTex, center, null, new Color(255, 205, 110) * 0.42f, 0f, origin, outer, SpriteEffects.None, 0f);

            Vector2 inner = new(
                textSize.X * 1.28f * pulse / _haloTex.Width,
                textSize.Y * 1.10f * pulse / _haloTex.Height);
            sb.Draw(_haloTex, center, null, new Color(255, 232, 180) * 0.34f, 0f, origin, inner, SpriteEffects.None, 0f);
        }

        /// <summary>
        /// 从名字下沿往上飘的金色光尘：与冰之吻的下落冰滴方向相反。
        /// x 走正弦摆动，越往上 alpha 越淡、尺寸越小。
        /// </summary>
        private static void DrawRisingGoldDust(SpriteBatch sb, Vector2 textMin, Vector2 textSize, float time)
        {
            if (_dustTex is null || _dustTex.IsDisposed)
                _dustTex = ModContent.Request<Texture2D>("Luxcinder/Assets/Textures/Particles/Particle_ShinyOrb").Value;

            const float Period = 3.0f;
            float[] fracs = { 0.18f, 0.38f, 0.58f, 0.78f, 0.92f };
            float bottomY = textMin.Y + textSize.Y + 1f;
            float riseHeight = MathF.Max(12f, textSize.Y + 16f);
            Vector2 origin = _dustTex.Size() * 0.5f;

            for (int i = 0; i < fracs.Length; i++)
            {
                float t = (time + i * (Period / fracs.Length)) % Period;
                float k = t / Period;                       // 0 = 刚离开名字，1 = 升到最高
                float x = textMin.X + textSize.X * fracs[i] + MathF.Sin(time * 1.6f + i * 2.1f) * 2f;
                float y = bottomY - riseHeight * (k * k);   // 起步慢、越往上越快
                float alpha = MathHelper.Clamp(1f - k, 0f, 1f);
                alpha *= alpha;                             // 顶部淡得更干净
                float scale = MathHelper.Lerp(0.14f, 0.05f, k);

                // 一条向上的短拖影，让光尘不像静止的点
                float streak = MathF.Max(2f, (bottomY - y) * 0.35f);
                sb.Draw(_dustTex, new Vector2(x, y + streak * 0.5f), null,
                    new Color(255, 205, 110) * (0.20f * alpha), 0f, origin,
                    new Vector2(0.05f, streak / _dustTex.Height), SpriteEffects.None, 0f);

                sb.Draw(_dustTex, new Vector2(x, y), null,
                    new Color(255, 220, 150) * (0.85f * alpha), 0f, origin, scale, SpriteEffects.None, 0f);
                sb.Draw(_dustTex, new Vector2(x, y), null,
                    Color.White * (0.70f * alpha), 0f, origin, scale * 0.45f, SpriteEffects.None, 0f);
            }
        }

        public override void AddRecipes()
        {
            CreateRecipe()
                .AddRecipeGroup(RecipeGroupID.Wood, 12)
                .AddIngredient(ItemID.FallenStar, 3)
                .AddTile(TileID.WorkBenches)
                .Register();
        }
    }
}
