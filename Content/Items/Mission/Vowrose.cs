using Luxcinder.Common.Graphics.Vfx;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.Localization;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Luxcinder.Systems.Vowrose;
using Luxcinder.Content.Rarities;
using Luxcinder.Common.Graphics;
using Luxcinder.Assets.Register;

namespace Luxcinder.Content.Items.Mission
{
	/// <summary>
	/// 誓约玫瑰（Vowrose · 双圈重设计版）。
	/// 佩戴展开誓约双圈：大圈（50 格，移动时 55）削弱环带内的敌人；
	/// 小圈（25 格，移动时 20）庇护主人——敌人在小圈内时按手持武器职业获得对应增益。
	/// buff 族见 Content/Buffs/Vowrose，插值与判定见 Systems/Vowrose/VowroseAuraSystem。
	/// </summary>
	public class Vowrose : ModItem
	{
		public override void SetStaticDefaults()
		{
			ItemID.Sets.ItemNoGravity[Item.type] = true;
		}

		public override void SetDefaults()
		{
			Item.width = 28;
			Item.height = 28;
			Item.accessory = true;
			Item.value = Item.sellPrice(0, 3, 0, 0);
			Item.rare = ModContent.RarityType<VowroseRarity>();
		}

		public override void UpdateAccessory(Player player, bool hideVisual)
		{
			// 誓约的温柔：佩戴者获得 10% 全伤害抗性
			player.endurance += 0.10f;

			// 装备栏可见性开关传给视觉系统（ExampleMod ExampleBoots 同款姿势）：隐藏时只藏圈/粒子，逻辑照常
			player.GetModPlayer<VowrosePlayer>().VanityHidden = hideVisual;
		}

		public override void PostUpdate()
		{
			// 使玫瑰微微发光
			Lighting.AddLight(Item.Center, new Vector3(0.6f, 0.8f, 1f) * 0.6f);
		}

		/// <summary>
		/// 动态说明（2026-11-15）：双圈 buff 由<b>手持武器职业</b>决定，所以描述必须跟着换——
		/// 手里换一把魔法杖，tooltip 当场从「破誓之痕」变成「魔力余波」。
		/// <para>
		/// 文字**不写死**：buff 名/说明直接取 <see cref="ModBuff.DisplayName"/>/<see cref="ModBuff.Description"/>，
		/// 与 Buffs 节同源，任何语言自动跟着走；职业名取 DamageClass 的本地化 DisplayName。
		/// 只有三句"标签"留在 Localization 的 VowroseTooltip 节。
		/// </para>
		/// </summary>
		public override void ModifyTooltips(List<TooltipLine> tooltips)
		{
			VowroseClass cls = VowroseAuraRules.GetClass(Main.LocalPlayer);
			VowroseAuraPalette.GetColors(cls, out Color outerCol, out Color innerCol);

			ModBuff outer = BuffLoader.GetBuff(VowroseAuraRules.OuterDebuff(cls));   // 大圈：对敌减益
			ModBuff inner = BuffLoader.GetBuff(VowroseAuraRules.InnerBuff(cls));     // 小圈：庇护增益

			tooltips.Add(MakeLine("VowroseVowClass", Language.GetTextValue(TipKey("ClassHeader"), ClassName(cls)), innerCol));
			AddBuffBlock(tooltips, "VowroseVowOuter", "OuterHeader", outer, outerCol);
			AddBuffBlock(tooltips, "VowroseVowInner", "InnerHeader", inner, innerCol);

			// 键位提示（2026-11-21）：U 播放 / 切歌，Y 收起音乐。键位名跟着玩家的实际改键走，不写死。
			string musicKey = global::Luxcinder.Luxcinder.VowroseMusicKeybind?.GetAssignedKeys().FirstOrDefault() ?? "U";
			string inspectKey = global::Luxcinder.Luxcinder.InspectKeybind?.GetAssignedKeys().FirstOrDefault() ?? "Y";
			tooltips.Add(MakeLine("VowroseMusicHint",
				Language.GetTextValue(TipKey("MusicHint"), musicKey, inspectKey), innerCol));
		}

		private static string TipKey(string name) => $"Mods.Luxcinder.VowroseTooltip.{name}";

		private TooltipLine MakeLine(string name, string text, Color? color = null)
			=> new(Mod, name, text) { OverrideColor = color };

		/// <summary>职业本地化名（职业外没有 DamageClass，走本地化键）。</summary>
		private static string ClassName(VowroseClass cls) => cls switch
		{
			VowroseClass.Melee => DamageClass.Melee.DisplayName.Value,
			VowroseClass.Summon => DamageClass.Summon.DisplayName.Value,
			VowroseClass.Ranged => DamageClass.Ranged.DisplayName.Value,
			VowroseClass.Magic => DamageClass.Magic.DisplayName.Value,
			_ => Language.GetTextValue(TipKey("OtherClass")),
		};

		/// <summary>一行"标签 · buff名"（按职业配色）+ 一行 buff 说明（缺文本就只出标签，不显示键名）。</summary>
		private void AddBuffBlock(List<TooltipLine> tooltips, string name, string headerKey, ModBuff buff, Color color)
		{
			if (buff is null)
				return;

			tooltips.Add(MakeLine(name, Language.GetTextValue(TipKey(headerKey), buff.DisplayName.Value), color));

			string desc = buff.Description?.Value;
			if (!string.IsNullOrWhiteSpace(desc) && !desc.StartsWith("Mods.", System.StringComparison.Ordinal))
				tooltips.Add(MakeLine(name + "Desc", desc));
		}

		private static Asset<Texture2D> _roseGlowTex;
		private static Asset<Texture2D> _roseNoiseTex;
		private static Asset<Texture2D> _kiraStarTex;

		/// <summary>
		/// 名字霓虹（1+2 混合版 · 金属铭牌材质）：背后双圈光晕（外圈大而暗、内圈小而亮）
		/// + 暗边（外圈暗警示色）+ 金属面字（VowroseName shader：柱面明暗 + 拉丝 + 白金高光带扫过，
		/// 亮部=内圈亮庇护色、暗部=外圈警示色，颜色全吃职业联动配色）。
		/// 不用 FrozenRarity shader——其硬编码冰蓝渐变 + 边缘 ×1.6 青色 glow 会把名字刷成过曝白团（截图251 实证）。
		/// 批次纪律：halo 用 Deferred+Additive 独立批；金属面字 Immediate → Apply → 再画。
		/// </summary>
		public override bool PreDrawTooltipLine(DrawableTooltipLine line, ref int yOffset)
		{
			string displayName = Lang.GetItemNameValue(Item.type);
			bool isName = line.Text == displayName || line.Text == Item.AffixName();
			if (!isName)
				return true;

			Vector2 pos = new Vector2(line.X, line.Y);
			Vector2 textSize = line.Font.MeasureString(line.Text);
			// 真实着墨框（读字形贴图 alpha，语言无关）：MeasureString.Y 是 LineSpacing、Padding 是字形整格，
			// 两者都带留白，用它摆光晕/星芒会在不同语言下跑偏
			Rectangle inkBox = TooltipNameFX.GetInkBounds(line.Font, line.Text);
			float time = Main.GlobalTimeWrappedHourly;

			// 职业联动双色：描边=大圈暗警示色，金属亮部=小圈亮庇护色
			VowroseClass cls = VowroseAuraRules.GetClass(Main.LocalPlayer);
			VowroseAuraPalette.GetColors(cls, out Color outerCol, out Color innerCol);
			float pulse = 0.5f + 0.5f * MathF.Sin(time * 2.2f);

			Effect metal = LuxShader.VowroseName;
			bool hasMetal = metal is { IsDisposed: false };
			Color faceColor = Color.Lerp(innerCol, Color.White, pulse * 0.35f);
			Matrix projection = Matrix.CreateOrthographicOffCenter(0f, Main.screenWidth, Main.screenHeight, 0f, 0f, 1f);

			SpriteBatch sb = Main.spriteBatch;
			if (hasMetal)
			{
				// 设参在 vanilla 批活跃时做（设参不渲染，无碍），随后按纪律 Apply 后再画
				_roseNoiseTex ??= ModContent.Request<Texture2D>("Luxcinder/Assets/Textures/SoftNoise", AssetRequestMode.ImmediateLoad);
				hasMetal = VfxMaterials.TryConfigureText(metal,new TextFieldMaterial(pos,textSize,
					outerCol.ToVector3(),innerCol.ToVector3()),projection,time,metallic:true);
				// 注意：sampler 参数不在 Parameters 集合里（运行时实证，Parameters["uNoise"]=null 会 NRE），
				// 噪声纹理按账本纪律在 Apply() 之后绑 GraphicsDevice.Textures[1]
			}

			sb.End();

			// 字体贴图被压缩（DXT）时 GetData 不可用 → 延迟渲染探针（RT 回读，Update 里做），仍然语言无关。
			// 绝不能在绘制里直接跑 RT 探针：切渲染目标会让 Viewport 缩小 → 整帧黑屏。
			if (inkBox.Width <= 0 || inkBox.Height <= 0)
				inkBox = TooltipNameFX.RequestInkBounds(line.Font, line.Text);
			if (inkBox.Width <= 0 || inkBox.Height <= 0)
				inkBox = new Rectangle(0, 0, (int)MathF.Ceiling(textSize.X), (int)MathF.Ceiling(textSize.Y));

			// 名字背后双圈光晕：外圈大而暗、内圈小而亮（TintForAdditive 铁律：RGB 载亮度、A 保持 255，避免 alpha 平方惩罚）
			_roseGlowTex ??= ModContent.Request<Texture2D>("Luxcinder/Assets/Textures/Particles/Particle_FusableBall");
			Vector2 haloCenter = pos + new Vector2(inkBox.X + inkBox.Width * 0.5f, inkBox.Y + inkBox.Height * 0.5f);
			float breathe = 1f + MathF.Sin(time * 3f) * 0.08f;
			Texture2D glow = _roseGlowTex.Value;
			sb.Begin(SpriteSortMode.Deferred, BlendState.Additive, SamplerState.LinearClamp, DepthStencilState.None, Main.Rasterizer, null, Main.UIScaleMatrix);
			Vector2 haloScale = new(inkBox.Width * 1.9f * breathe / glow.Width, inkBox.Height * 2.6f * breathe / glow.Height);
			sb.Draw(glow, haloCenter, null, VowroseAuraSystem.TintForAdditive(outerCol, 0.16f), 0f, glow.Size() * 0.5f, haloScale, SpriteEffects.None, 0f);
			Vector2 innerScale = new(inkBox.Width * 1.6f * breathe / glow.Width, inkBox.Height * 1.9f * breathe / glow.Height);
			sb.Draw(glow, haloCenter, null, VowroseAuraSystem.TintForAdditive(innerCol, 0.10f), 0f, glow.Size() * 0.5f, innerScale, SpriteEffects.None, 0f);

			// Kira 星芒：「瑰」字右上角周期快闪（Particle_KiraStar 128×128）
			_kiraStarTex ??= ModContent.Request<Texture2D>("Luxcinder/Assets/Textures/Particles/Particle_KiraStar", AssetRequestMode.ImmediateLoad);
			int kiraIdx = line.Text.IndexOf('瑰');
			if (kiraIdx < 0)
				kiraIdx = line.Text.Length - 1;
			float charW = textSize.X / Math.Max(1, line.Text.Length);
			Vector2 kiraPos = new(pos.X + inkBox.X + charW * (kiraIdx + 0.88f), pos.Y + inkBox.Y - 3f);
			float t = time % 2.4f / 2.4f;
			float mainFlash = FlashWindow(t, 0.04f, 0.34f);
			float miniFlash = FlashWindow(t, 0.55f, 0.78f) * 0.5f;
			float flash = mainFlash + miniFlash;
			if (flash > 0.01f)
			{
				Texture2D star = _kiraStarTex.Value;
				float starScale = charW * (1.8f + 2.2f * mainFlash) / star.Width;
				sb.Draw(star, kiraPos, null, VowroseAuraSystem.TintForAdditive(Color.Lerp(innerCol, Color.White, 0.65f), flash), time * 1.2f, star.Size() * 0.5f, starScale, SpriteEffects.None, 0f);
			}
			sb.End();

			// 暗边（外圈暗警示色）+ 无 shader 时的素面兜底
			sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState, DepthStencilState.None, Main.Rasterizer, null, Main.UIScaleMatrix);
			TooltipNameFX.DrawNeonOutline(sb, line, pos, outerCol, 2f);
			if (!hasMetal)
				TooltipNameFX.DrawFace(sb, line, pos, faceColor);
			sb.End();

			// 金属面字：Immediate → Apply → 画（15+ 证据点纪律）
			if (hasMetal)
			{
				sb.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, SamplerState.LinearClamp, DepthStencilState.None, Main.Rasterizer, null, projection);
				metal.CurrentTechnique.Passes[0].Apply();
				Main.instance.GraphicsDevice.Textures[1] = _roseNoiseTex.Value;
				TooltipNameFX.DrawFace(sb, line, pos, Color.White);
				sb.End();
				sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState, DepthStencilState.None, Main.Rasterizer, null, Main.UIScaleMatrix);
			}
			return false;
		}

		/// <summary>窗口内的正弦闪现曲线（0→1→0），窗口外恒 0。</summary>
		private static float FlashWindow(float t, float start, float end)
		{
			if (t < start || t > end)
				return 0f;
			float k = (t - start) / (end - start);
			return MathF.Sin(k * MathHelper.Pi);
		}
	}
}
