using Luxcinder.Content.Items.QuenchedSeries;
using Luxcinder.Content.Projectiles.QuenchedSeries;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ModLoader;

namespace Luxcinder.Content.Players
{
	/// <summary>
	/// 纵火者绘制层：弓设了 <c>Item.noUseGraphic</c>，由这一层负责。
	/// 闲置时弓不占手、也不漂浮（什么都不画）；左键射箭时按原版持弓变换回到手上；
	/// 右键抛弓时跟着手臂甩出去，飞出去后整层隐藏，飞回来重新收好。
	/// </summary>
	public sealed class ArsonistHandLayer : PlayerDrawLayer
	{
		public override Position GetDefaultPosition() => new AfterParent(PlayerDrawLayers.HeldItem);

		public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
		{
			Player player = drawInfo.drawPlayer;
			return player is not null && player.HeldItem.ModItem is Arsonist && !BowIsOut(player);
		}

		/// <summary>
		/// 用弹幕计数判断弓是否离手：回旋镖是同步弹幕，远程客户端也能正确隐藏手上的弓；
		/// 不依赖只有 owner 才会写的 <see cref="ArsonistPlayer.BowInFlight"/>。
		/// </summary>
		private static bool BowIsOut(Player player)
			=> player.ownedProjectileCounts[ModContent.ProjectileType<ArsonistBoomerang>()] > 0;

		protected override void Draw(ref PlayerDrawSet drawInfo)
		{
			Player player = drawInfo.drawPlayer;
			if (player.HeldItem.ModItem is not Arsonist || BowIsOut(player))
				return;

			Texture2D texture = TextureAssets.Item[player.HeldItem.type].Value;
			if (texture is null || texture.IsDisposed)
				return;

			Item held = player.HeldItem;
			float scale = player.GetAdjustedItemScale(held);
			Color light = Lighting.GetColor((int)(player.Center.X / 16f), (int)(player.Center.Y / 16f));
			var bp = player.GetModPlayer<ArsonistPlayer>();

			if (bp.ThrowPending)
			{
				// 抛弓动作：弓跟着前手走，角度吃手臂摆动角
				float armRotation = bp.ThrowAngle - MathHelper.PiOver2;
				Vector2 hand = player.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, armRotation);
				hand.Y += player.gfxOffY;

				Vector2 origin = texture.Size() * 0.5f;
				SpriteEffects effects = player.direction == -1 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
				AddBowLayers(drawInfo, texture, hand - Main.screenPosition, origin,
					bp.ThrowBowAngle, scale, effects, light);
				return;
			}

			if (player.itemAnimation > 0)
			{
				// —— 左键射箭：原版 ApplyUseStyle 每帧刷新 ItemLocation/itemRotation ——
				// —— 与 SourceSpiritBowInspectDrawLayer 的 useStyle == 5 分支一致 ——
				Vector2 holdout = Main.DrawPlayerItemPos(player.gravDir, held.type);
				int anchorX = (int)holdout.X;

				Vector2 holdPos = new(
					(int)(drawInfo.ItemLocation.X - Main.screenPosition.X),
					(int)(drawInfo.ItemLocation.Y - Main.screenPosition.Y + holdout.Y));

				// 使用中把弓贴图往身体内侧收 4px（沿瞄准反方向），避免看起来浮在手臂外面
				float facing = player.direction == 0 ? 1f : player.direction;
				Vector2 aimDir = new Vector2(facing, 0f).RotatedBy(player.itemRotation);
				holdPos -= aimDir * 4f;

				Vector2 holdOrigin = player.direction == -1
					? new Vector2(texture.Width + anchorX, texture.Height / 2f)
					: new Vector2(-anchorX, texture.Height / 2f);

				AddBowLayers(drawInfo, texture, holdPos, holdOrigin, player.itemRotation, scale,
					drawInfo.itemEffect, light);
			}

			// 闲置：既不在手上也不漂浮，弓不画（射箭/抛弓/飞行时才出现）
		}

		/// <summary>两层暖色辉光 + 本体，共用同一套变换。</summary>
		private static void AddBowLayers(PlayerDrawSet drawInfo, Texture2D texture, Vector2 position,
			Vector2 origin, float rotation, float scale, SpriteEffects effects, Color light)
		{
			drawInfo.DrawDataCache.Add(new DrawData(texture, position, null,
				new Color(255, 120, 40) * 0.20f, rotation, origin, scale * 1.12f, effects, 0));
			drawInfo.DrawDataCache.Add(new DrawData(texture, position, null,
				new Color(255, 205, 130) * 0.30f, rotation, origin, scale * 1.05f, effects, 0));
			drawInfo.DrawDataCache.Add(new DrawData(texture, position, null,
				light, rotation, origin, scale, effects, 0));
		}
	}
}
