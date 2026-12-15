using Luxcinder.Content.Items.BOSS_Booty.NightmareCore;
using Luxcinder.Content.Projectiles.MeleeSwing.NightmareContract_Weapon;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ModLoader;

namespace Luxcinder.Content.Players
{
	/// <summary>
	/// 噩梦契约狂暴时的<b>常驻手持刀</b>（2026-12-12，DxP）：
	/// 不攻击时也把刀画在手里，拖地姿态直接吃
	/// <see cref="NightmareContractPlayer.DragBladeRotation"/>。
	/// </summary>
	public sealed class NightmareContractHeldBladeLayer : PlayerDrawLayer
	{
		/// <summary>贴图里握把的像素位置（58×62）。</summary>
		private const float HiltX = 7f;
		private const float HiltY = 56f;

		public override Position GetDefaultPosition() => new AfterParent(PlayerDrawLayers.HeldItem);

		protected override void Draw(ref PlayerDrawSet drawInfo)
		{
			Player player = drawInfo.drawPlayer;
			var mp = player.GetModPlayer<NightmareContractPlayer>();

			if (mp.IdleBladeFade <= 0.01f || player.dead || !player.active)
				return;

			if (player.HeldItem.ModItem is not NightmareContract)
				return;

			// 挥砍中由 NightmareContractSwing 自己画刀
			if (player.ownedProjectileCounts[ModContent.ProjectileType<NightmareContractSwing>()] > 0)
				return;

			if (player.itemAnimation > 0)
				return;

			float alpha = mp.IdleBladeFade;
			Vector2 hand = mp.IdleBladeHandPosition;
			Vector2 drawPos = hand - Main.screenPosition;

			Texture2D texture = TextureAssets.Item[ModContent.ItemType<NightmareContract>()].Value;
			if (texture is null || texture.IsDisposed)
				return;

			bool right = player.direction >= 0;
			Vector2 origin = right
				? new Vector2(HiltX, HiltY)
				: new Vector2(texture.Width - HiltX, HiltY);
			float rotationOffset = right
				? -NightmareSlashMotion.BladeAxisRight
				: -NightmareSlashMotion.BladeAxisLeft;
			SpriteEffects effects = right ? SpriteEffects.None : SpriteEffects.FlipHorizontally;

			Color light = Lighting.GetColor((int)(hand.X / 16f), (int)(hand.Y / 16f));
			Color body = Color.Lerp(light, Color.White, 0.2f) * alpha;

			// 拖地时用玩家侧算好的旋转（刀尖正好压在地面上）；
			// 平时刀尖朝上、狂暴待机刀尖朝后下。
			float idleDirection = mp.IsRaging || mp.ErosionValue >= 50f
				? mp.IdleBladeAngle
				: (right ? -MathHelper.PiOver4 : MathHelper.Pi + MathHelper.PiOver4);
			float rotation = mp.DragActive ? mp.DragBladeRotation : idleDirection + rotationOffset;

			// 紫色底辉
			drawInfo.DrawDataCache.Add(new DrawData(texture, drawPos, null,
				new Color(130, 50, 200) * (0.32f * alpha), rotation, origin,
				1.14f * NightmareSlashMotion.BladeScale, effects, -1));

			drawInfo.DrawDataCache.Add(new DrawData(texture, drawPos, null,
				body, rotation, origin, NightmareSlashMotion.BladeScale, effects, -1));
		}
	}
}
