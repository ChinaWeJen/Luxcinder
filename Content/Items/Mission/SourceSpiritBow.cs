using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.Audio;
using Terraria.UI.Chat;
using ReLogic.Content;
using Luxcinder.Content.Players;
using Luxcinder.Content.Projectiles.Mission;
using Luxcinder.Assets.Register;
using Luxcinder.Common.Graphics;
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
            // 使用/攻击即取消检视：弓立刻回手，星环与浮弓当场化星尘消散
            var lp = player.GetModPlayer<LuxcinderPlayer>();
            if (lp.SourceSpiritBowInspecting)
                lp.CancelSourceSpiritBowInspect(spawnDust: true);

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

        public override void HoldItem(Player player)
        {
            // 金白圣光常驻；弓悬在头顶时在浮弓位置加强
            Lighting.AddLight(player.Center, 0.35f, 0.27f, 0.13f);
            var lp = player.GetModPlayer<LuxcinderPlayer>();
            if (lp.SourceSpiritBowInspecting && lp.BowInspectPhase >= 1)
                Lighting.AddLight(lp.BowInspectFloatPos, 0.65f, 0.48f, 0.22f);
        }

        /// <summary>
        /// 检视期间（从按下检视键起）隐藏原版持弓绘制；悬浮弓由
        /// SourceSpiritBowInspectDrawLayer 统一排队 DrawData 绘制——阶段 0 画在手上，
        /// 之后平滑升到头顶，保证"射视觉弹那几秒"弓也可见。
        /// </summary>
        public override bool ModifyItemDraw(ref PlayerDrawSet drawInfo, ref DrawData drawData, ref DrawData? coloredDrawData, ref DrawData? glowmaskDrawData)
        {
            var lp = drawInfo.drawPlayer.GetModPlayer<LuxcinderPlayer>();
            if (lp.SourceSpiritBowInspecting)
                return false;
            return true;
        }

        public override bool PreDrawTooltipLine(DrawableTooltipLine line, ref int yOffset)
        {
            bool isName = line.Text == Lang.GetItemNameValue(Item.type) || line.Text == Item.AffixName();
            if (!isName)
                return true;

            var pos = new Vector2(line.X, line.Y);
            var textSize = line.Font.MeasureString(line.Text);

            // 真实着墨框（读字形贴图 alpha，语言无关）：MeasureString 的 Y 是 LineSpacing，
            // CJK 远大于字高；Padding 是字形整格（含透明留白）——两者都会把特效摆偏。
            Rectangle inkBox = TooltipNameFX.GetInkBounds(line.Font, line.Text);
            float time = Main.GlobalTimeWrappedHourly;

            var sb = Main.spriteBatch;
            sb.End();

            // 字体贴图被压缩（DXT）时 GetData 不可用 → 延迟渲染探针（RT 回读，Update 里做），仍然语言无关。
            // 绝不能在绘制里直接跑 RT 探针：切渲染目标会让 Viewport 缩小 → 整帧黑屏。
            if (inkBox.Width <= 0 || inkBox.Height <= 0)
                inkBox = TooltipNameFX.RequestInkBounds(line.Font, line.Text);
            if (inkBox.Width <= 0 || inkBox.Height <= 0)
                inkBox = new Rectangle(0, 0, (int)MathF.Ceiling(textSize.X), (int)MathF.Ceiling(textSize.Y));

            // 光晕
            sb.Begin(SpriteSortMode.Deferred, BlendState.Additive, SamplerState.LinearClamp, DepthStencilState.None, Main.Rasterizer, null, Main.UIScaleMatrix);
            DrawGoldHalo(sb, pos, textSize, inkBox, time);
            //  上升光尘 
            DrawRisingGoldDust(sb, pos, textSize, inkBox, time);
            sb.End();

            // tt 金边 + 暖白面 
            sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, DepthStencilState.None, Main.Rasterizer, null, Main.UIScaleMatrix);
            TooltipNameFX.DrawNeonOutline(sb, line, pos, new Color(255, 205, 110) * 0.85f, 2f);
            TooltipNameFX.DrawFace(sb, line, pos);
            sb.End();

            // 星环（画在名字之上：两圈贴着字面走，俯视土星环的感觉）
            DrawPortalOrbits(sb, pos, inkBox, time);

            // 还原成 tML 预期的 UI 批次状态
            sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState, DepthStencilState.None, Main.Rasterizer, null, Main.UIScaleMatrix);

            return false;
        }

        private static Texture2D _portalPixel;
        private static Asset<Texture2D> _portalNoise;

        /// <summary>
        /// 名字星环（PortalOrbit 去芯 shader）：两条"很扁的椭圆"沿字块的两条对角线挂住名字——
        /// 环 1 长轴端点 = 「源」左上角 → 「弓」右下角（+对角线角）；
        /// 环 2 长轴端点 = 「源」左下角 → 「弓」右上角（−对角线角）。
        /// 中心与短轴取<b>真实着墨框</b>（TooltipNameFX.GetInkVerticalBounds），不取 MeasureString.Y——
        /// 后者是 LineSpacing，CJK/英文/日文各自不同，用它会整圈掉到字下面（语言无关要求）。
        /// 批次纪律：Immediate → 设参 → Apply → Textures[1] 绑噪声 → 画（sampler 不在 Parameters 集合，运行时实证）。
        /// </summary>
        private static void DrawPortalOrbits(SpriteBatch sb, Vector2 textMin, Rectangle inkBox, float time)
        {
            Effect effect = LuxShader.PortalOrbit;
            if (effect is not { IsDisposed: false })
                return;

            if (_portalPixel is null)
            {
                _portalPixel = new Texture2D(Main.instance.GraphicsDevice, 1, 1);
                _portalPixel.SetData(new[] { Color.White });
            }
            _portalNoise ??= ModContent.Request<Texture2D>("Luxcinder/Assets/Textures/SoftNoise", AssetRequestMode.ImmediateLoad);

            // 着墨框中心（字形真实笔画范围，语言无关）
            Vector2 center = textMin + new Vector2(inkBox.X + inkBox.Width * 0.5f, inkBox.Y + inkBox.Height * 0.5f);
            float diagAngle = MathF.Atan2(inkBox.Height, inkBox.Width);                                  // 字墨块对角线倾角
            float ringA = MathF.Sqrt(inkBox.Width * inkBox.Width + inkBox.Height * inkBox.Height) * 0.5f + 2f; // 长轴半 = 对角线一半 + 2
            float ringB = inkBox.Height * 0.5f + 3f;                                                      // 短轴半 = 字墨半高 + 3（弧线抬到笔画外，不被亮金字吃掉）
            // shader 里环落在归一化半径 0.3705 处，精灵尺寸 = 环半径 / 0.3705
            Vector2 scale = new(ringA / 0.3705f, ringB / 0.3705f);

            Matrix projection = Matrix.CreateOrthographicOffCenter(0f, Main.screenWidth, Main.screenHeight, 0f, 0f, 1f);
            effect.Parameters["MatrixTransform"].SetValue(projection);
            effect.Parameters["uTime"].SetValue(time);          // 转速/流光速度全部在 shader 里的 SPIN_REV_PER_SEC 定
            effect.Parameters["uProgress"].SetValue(1f);
            effect.Parameters["uSpriteSize"].SetValue(scale);   // 环带按像素等宽算，需要精灵实际尺寸
            // 主题色：源灵金（暗金→亮金），与名字金边/金色光尘同源
            effect.Parameters["uColorMain"].SetValue(new Vector3(0.62f, 0.38f, 0.10f));
            effect.Parameters["uColorSecondary"].SetValue(new Vector3(1.0f, 0.86f, 0.48f));
            // sampler 参数不在 Parameters 集合里（运行时实证），噪声在 Apply() 之后绑 Textures[1]

            Vector2 origin = new(0.5f);
            sb.Begin(SpriteSortMode.Immediate, BlendState.Additive, SamplerState.LinearWrap, DepthStencilState.None, Main.Rasterizer, null, projection);
            effect.CurrentTechnique.Passes[0].Apply();
            Main.instance.GraphicsDevice.Textures[1] = _portalNoise.Value;
            // 环 1：源左上 → 弓右下（屏幕坐标 Y 向下，正角=顺时针）
            sb.Draw(_portalPixel, center, null, Color.White, diagAngle, origin, scale, SpriteEffects.None, 0f);
            effect.CurrentTechnique.Passes[0].Apply();
            Main.instance.GraphicsDevice.Textures[1] = _portalNoise.Value;
            // 环 2：源左下 → 弓右上
            sb.Draw(_portalPixel, center, null, Color.White, -diagAngle, origin, scale, SpriteEffects.None, 0f);
            sb.End();
        }

        private static Texture2D _haloTex;
        private static Texture2D _dustTex;

        private static void DrawGoldHalo(SpriteBatch sb, Vector2 textMin, Vector2 textSize, Rectangle inkBox, float time)
        {
            if (_haloTex is null || _haloTex.IsDisposed)
                _haloTex = ModContent.Request<Texture2D>("Luxcinder/Assets/Textures/Particles/Particle_FusableBall").Value;

            float pulse = 1f + MathF.Sin(time * 3f) * 0.08f;
            Vector2 center = textMin + new Vector2(inkBox.X + inkBox.Width * 0.5f, inkBox.Y + inkBox.Height * 0.5f);
            Vector2 origin = _haloTex.Size() * 0.5f;

            Vector2 outer = new(
                inkBox.Width * 1.6f * pulse / _haloTex.Width,
                inkBox.Height * 2.4f * pulse / _haloTex.Height);
            sb.Draw(_haloTex, center, null, new Color(255, 205, 110) * 0.42f, 0f, origin, outer, SpriteEffects.None, 0f);

            Vector2 inner = new(
                inkBox.Width * 1.35f * pulse / _haloTex.Width,
                inkBox.Height * 1.8f * pulse / _haloTex.Height);
            sb.Draw(_haloTex, center, null, new Color(255, 232, 180) * 0.34f, 0f, origin, inner, SpriteEffects.None, 0f);
        }

        /// <summary>
        /// 从名字下沿往上飘的金色光尘：与冰之吻的下落冰滴方向相反。
        /// x 走正弦摆动，越往上 alpha 越淡、尺寸越小。
        /// </summary>
        private static void DrawRisingGoldDust(SpriteBatch sb, Vector2 textMin, Vector2 textSize, Rectangle inkBox, float time)
        {
            if (_dustTex is null || _dustTex.IsDisposed)
                _dustTex = ModContent.Request<Texture2D>("Luxcinder/Assets/Textures/Particles/Particle_ShinyOrb").Value;

            const float Period = 3.0f;
            float[] fracs = { 0.18f, 0.38f, 0.58f, 0.78f, 0.92f };
            float bottomY = textMin.Y + inkBox.Bottom + 1f;        // 字墨下沿（不是行高下沿）
            float riseHeight = MathF.Max(12f, inkBox.Height + 16f);
            var origin = _dustTex.Size() * 0.5f;

            for (int i = 0; i < fracs.Length; i++)
            {
                float t = (time + i * (Period / fracs.Length)) % Period;
                float k = t / Period;                       // 0 = 刚离开名字，1 = 升到最高
                float x = textMin.X + inkBox.X + inkBox.Width * fracs[i] + MathF.Sin(time * 1.6f + i * 2.1f) * 2f;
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
