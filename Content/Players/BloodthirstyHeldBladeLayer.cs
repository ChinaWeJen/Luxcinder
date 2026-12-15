using Luxcinder.Content.Items.BOSS_Booty.FleshSacrificeFang;
using Luxcinder.Content.Projectiles.FleshSacrificeFang;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ModLoader;

namespace Luxcinder.Content.Players
{
	/// <summary>
	/// 狂暴时的<b>常驻手持刀</b>（2026-11-21，DxP：不攻击也要看得见刀）。
	/// <para>
	/// 层位置和源灵弓检视层一致（<c>HeldItem</c> 之后），只在
	/// 「手持嗜血之刃 + 狂暴 + 当前没有挥砍弹幕」时画；淡入淡出吃
	/// <see cref="BloodthirstyBladePlayer.IdleBladeFade"/>。
	/// </para>
	/// <para>全身前倾由 <see cref="BloodthirstyBladePlayer.TransformDrawData"/> 统一处理，
	/// 这里加进 DrawDataCache 的刀会跟着一起倾斜。</para>
	/// </summary>
	public sealed class BloodthirstyHeldBladeLayer : PlayerDrawLayer
	{
		/// <summary>贴图里握把的像素位置：58×72 的中心 (29,36) + 偏移 (-22,29) = (7,65)。</summary>
		private const float HiltX = 7f;
		private const float HiltY = 65f;

		public override Position GetDefaultPosition() => new AfterParent(PlayerDrawLayers.HeldItem);

		protected override void Draw(ref PlayerDrawSet drawInfo)
		{
			Player player = drawInfo.drawPlayer;
			var bp = player.GetModPlayer<BloodthirstyBladePlayer>();

			if (bp.IdleBladeFade <= 0.01f || player.dead || !player.active)
				return;

			if (player.HeldItem.ModItem is not BloodthirstyBlade)
				return;

			// 挥砍中由 BloodthirstySwing 自己画刀，避免两把刀叠在一起
			if (player.ownedProjectileCounts[ModContent.ProjectileType<BloodthirstySwing>()] > 0)
				return;

			if (player.itemAnimation > 0)
				return;

			float alpha = bp.IdleBladeFade;
			float angle = bp.IdleBladeAngle;
			Vector2 hand = bp.IdleBladeHandPosition;
			Vector2 drawPos = hand - Main.screenPosition;

			Texture2D texture = TextureAssets.Item[ModContent.ItemType<BloodthirstyBlade>()].Value;
			if (texture is null || texture.IsDisposed)
				return;

			Vector2 origin;
			float rotationOffset;
			SpriteEffects effects;

			if (player.direction >= 0)
			{
				origin = new Vector2(HiltX, HiltY);
				rotationOffset = MathHelper.PiOver4;
				effects = SpriteEffects.None;
			}
			else
			{
				origin = new Vector2(texture.Width - HiltX, HiltY);
				rotationOffset = MathHelper.Pi - MathHelper.PiOver4;
				effects = SpriteEffects.FlipHorizontally;
			}

			Color light = Lighting.GetColor((int)(hand.X / 16f), (int)(hand.Y / 16f));
			Color body = Color.Lerp(light, Color.White, 0.22f) * alpha;

			// 拖地时用玩家侧算好的旋转（刀尖正好压在地面上）
			float rotation = bp.DragActive ? bp.DragBladeRotation : angle + rotationOffset;

			// 血色底辉：同一张图放大一圈、压暗红（AlphaBlend 下不会削顶成白）
			drawInfo.DrawDataCache.Add(new DrawData(texture, drawPos, null,
				new Color(190, 30, 40) * (0.32f * alpha), rotation, origin,
				1.14f * BloodthirstyBladePlayer.BladeScale, effects, -1));

			drawInfo.DrawDataCache.Add(new DrawData(texture, drawPos, null,
				body, rotation, origin, BloodthirstyBladePlayer.BladeScale, effects, -1));
		}
	}
}
