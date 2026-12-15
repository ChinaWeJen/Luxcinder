using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ModLoader;

namespace Luxcinder.Content.Players
{
	/// <summary>
	/// 右键特殊射击的持弓绘制：只在 <see cref="BowAltShotPosePlayer.PoseTimer"/> 期间、
	/// 且原版没有自己画弓（itemAnimation == 0）时补画一把在手上。
	/// 左键正在使用时 itemAnimation > 0，原版会画，这里不重复画。
	/// </summary>
	public sealed class BowAltShotPoseLayer : PlayerDrawLayer
	{
		public override Position GetDefaultPosition() => new AfterParent(PlayerDrawLayers.HeldItem);

		public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
		{
			Player player = drawInfo.drawPlayer;
			if (player is null || player.itemAnimation > 0)
				return false;

			var pose = player.GetModPlayer<BowAltShotPosePlayer>();
			return pose.PoseTimer > 0 && pose.IsPoseBow(player.HeldItem);
		}

		protected override void Draw(ref PlayerDrawSet drawInfo)
		{
			Player player = drawInfo.drawPlayer;
			var pose = player.GetModPlayer<BowAltShotPosePlayer>();
			if (player.itemAnimation > 0 || pose.PoseTimer <= 0 || !pose.IsPoseBow(player.HeldItem))
				return;

			Texture2D texture = TextureAssets.Item[player.HeldItem.type].Value;
			if (texture is null || texture.IsDisposed)
				return;

			Item held = player.HeldItem;
			float scale = player.GetAdjustedItemScale(held);

			// —— 原版持弓变换（与 SourceSpiritBowInspectDrawLayer 的 useStyle == 5 分支一致）——
			Vector2 holdout = Main.DrawPlayerItemPos(player.gravDir, held.type);
			int anchorX = (int)holdout.X;

			Vector2 holdPos = new(
				(int)(drawInfo.ItemLocation.X - Main.screenPosition.X),
				(int)(drawInfo.ItemLocation.Y - Main.screenPosition.Y + holdout.Y));

			Vector2 holdOrigin = player.direction == -1
				? new Vector2(texture.Width + anchorX, texture.Height / 2f)
				: new Vector2(-anchorX, texture.Height / 2f);

			Color light = Lighting.GetColor((int)(player.Center.X / 16f), (int)(player.Center.Y / 16f));
			drawInfo.DrawDataCache.Add(new DrawData(texture, holdPos, null, light,
				player.itemRotation, holdOrigin, scale, drawInfo.itemEffect, 0));
		}
	}
}
