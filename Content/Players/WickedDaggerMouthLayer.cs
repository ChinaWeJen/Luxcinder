using Luxcinder.Content.Items.BOSS_Booty.FleshSacrificeFang;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ModLoader;

namespace Luxcinder.Content.Players
{
	/// <summary>
	/// 癫狂准备 / 猛扑时把邪恶血匕画在嘴前（猫科伏地咬刀）。
	/// 手部层在 <see cref="WickedBloodDaggerDrawLayer"/> 里会跳过，不会重复。
	/// </summary>
	public sealed class WickedDaggerMouthLayer : PlayerDrawLayer
	{
		private const float GripX = 16f;
		private const float GripY = 47f;

		public override Position GetDefaultPosition() => new AfterParent(PlayerDrawLayers.Head);

		protected override void Draw(ref PlayerDrawSet drawInfo)
		{
			Player player = drawInfo.drawPlayer;
			var bp = player.GetModPlayer<WickedBloodDaggerPlayer>();

			if (!bp.InMadnessPose || player.HeldItem.ModItem is not WickedBloodDagger)
				return;

			Texture2D texture = TextureAssets.Item[player.HeldItem.type].Value;
			if (texture is null || texture.IsDisposed)
				return;

			int direction = player.direction >= 0 ? 1 : -1;
			Vector2 origin = direction >= 0
				? new Vector2(GripX, GripY)
				: new Vector2(texture.Width - GripX, GripY);

			float desiredAngle = direction >= 0 ? 0f : MathHelper.Pi;
			float rotationOffset = direction >= 0
				? MathHelper.PiOver4
				: MathHelper.Pi - MathHelper.PiOver4;
			SpriteEffects effects = direction >= 0
				? SpriteEffects.None
				: SpriteEffects.FlipHorizontally;

			Vector2 mouth = player.Center + new Vector2(direction * 8f, -12f + player.gfxOffY);
			Color color = Lighting.GetColor((int)(player.Center.X / 16f), (int)(player.Center.Y / 16f));

			drawInfo.DrawDataCache.Add(new DrawData(
				texture,
				mouth - Main.screenPosition,
				null,
				color,
				desiredAngle + rotationOffset,
				origin,
				0.55f,
				effects,
				-1));
		}
	}
}
