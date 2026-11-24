using System;
using Luxcinder.Assets.Register;
using Luxcinder.Common.Graphics.Vfx;
using Luxcinder.Content.Players;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.BOSS_Booty.NightmareCore
{
	/// <summary>
	/// 梦核碎片（专家）—— 外观是视力检测表上那栋红房子。
	/// 血量越低，身边浮现的虚影越多（左下 → 右下 → 右上 → 左上）；
	/// 受击时抵消该次伤害并闪现到「背离光标方向」最近的那个虚影处，不产生无敌帧。
	/// 背包里的紫色光晕由 <c>DreamcoreHalo.fx</c> 实时绘制（贴图本身已去背，不再烤进像素）。
	/// 具体逻辑在 <see cref="DreamcoreFragmentPlayer"/> 里。
	/// </summary>
	public class DreamcoreFragment : ModItem
	{
		/// <summary>背包紫晕开关：false 就只显示干净的贴图（回滚用）。</summary>
		private const bool DrawInventoryHalo = true;

		private static Texture2D _whitePixel;

		public override void SetDefaults()
		{
			Item.width = 24;
			Item.height = 16;
			Item.accessory = true;
			Item.value = Item.sellPrice(0, 5, 0, 0);
			Item.rare = ItemRarityID.Expert;
		}

		public override void UpdateAccessory(Player player, bool hideVisual)
		{
			player.GetModPlayer<DreamcoreFragmentPlayer>().Equipped = true;
		}

		public override void Unload()
		{
			_whitePixel = null;
		}

		public override bool PreDrawInInventory(SpriteBatch spriteBatch, Vector2 position, Rectangle frame,
			Color drawColor, Color itemColor, Vector2 origin, float scale)
		{
			if (DrawInventoryHalo)
				TryDrawHalo(spriteBatch, position, scale);

			return true;
		}

		/// <summary>
		/// 背包/热键栏里的紫色光晕。
		/// 批次沿用 Calamity 验证过的写法：End → Begin(Immediate + Additive + UIScaleMatrix) → 画 → End → Begin(Deferred, UI)。
		/// </summary>
		private static bool TryDrawHalo(SpriteBatch spriteBatch, Vector2 position, float scale)
		{
			Effect effect = LuxShader.DreamcoreHalo;
			Texture2D noise = LuxNoiseTextures.Soft;
			if (effect is null || effect.IsDisposed || noise is null || noise.IsDisposed)
				return false;

			if (_whitePixel is null || _whitePixel.IsDisposed)
			{
				_whitePixel = new Texture2D(Main.instance.GraphicsDevice, 1, 1);
				_whitePixel.SetData(new[] { Color.White });
			}

			// 房子贴图是 24×15 的扁形，光晕跟着做成椭圆
			Vector2 size = new Vector2(76f, 58f) * scale;
			Matrix ui = Main.UIScaleMatrix;

			Matrix projection = Matrix.CreateOrthographicOffCenter(
				0f,
				Main.instance.GraphicsDevice.Viewport.Width,
				Main.instance.GraphicsDevice.Viewport.Height,
				0f,
				0f,
				1f);

			Vector3 primary = new Color(86, 30, 130).ToVector3();
			Vector3 secondary = new Color(208, 120, 255).ToVector3();
			float progress = Main.GlobalTimeWrappedHourly * 0.35f % 1f;

			spriteBatch.End();
			spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.Additive, null, null, null, null, ui);

			if (VfxMaterials.TryConfigureSpriteField(
					effect,
					new SpriteFieldMaterial(progress, size, primary, secondary),
					ui * projection,
					Main.GlobalTimeWrappedHourly))
			{
				effect.CurrentTechnique.Passes[0].Apply();
				Main.instance.GraphicsDevice.Textures[1] = noise;
				Main.instance.GraphicsDevice.SamplerStates[1] = SamplerState.LinearWrap;

				spriteBatch.Draw(_whitePixel, position, null, Color.White, 0f, new Vector2(0.5f),
					size, SpriteEffects.None, 0f);
			}

			spriteBatch.End();
			spriteBatch.Begin(SpriteSortMode.Deferred, null, null, null, null, null, ui);

			return true;
		}
	}
}
