using System.Collections.Generic;
using Luxcinder.Content.Items.BOSS_Booty.NightmareCore;
using Luxcinder.Content.Projectiles.MeleeSwing.NightmareContract_Weapon;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;

namespace Luxcinder.Content.Players
{
	/// <summary>
	/// 双刀形态的残影剪影（2026-12-12，DxP）：
	/// <list type="bullet">
	/// <item>攻击时在 0.2 秒前的位置生成、会补刀的 <see cref="NightmareContractEcho"/>；</item>
	/// <item>移动时每 3 帧留一个 <see cref="NightmareContractPlayer.AfterimagePoint"/> 采样。</item>
	/// </list>
	/// 两种都把玩家本帧的 DrawData 复制到对应位置，做出一串紫色残影。
	/// <para>做法照 <c>BloodthirstyAfterimageLayer</c>：层内不碰 SpriteBatch，只排队 DrawData。</para>
	/// </summary>
	public sealed class NightmareEchoAfterimageLayer : PlayerDrawLayer
	{
		private const int MaxEchoes = 3;
		private static readonly Color EchoTint = new Color(185, 95, 255);
		private static readonly Color MoveTint = new Color(165, 75, 235);

		public override Position GetDefaultPosition() => PlayerDrawLayers.AfterLastVanillaLayer;

		protected override void Draw(ref PlayerDrawSet drawInfo)
		{
			Player player = drawInfo.drawPlayer;
			if (drawInfo.DrawDataCache.Count == 0)
				return;

			if (player.HeldItem.ModItem is not NightmareContract)
				return;

			var mp = player.GetModPlayer<NightmareContractPlayer>();
			IReadOnlyList<NightmareContractPlayer.AfterimagePoint> afterimages = mp.Afterimages;

			List<NightmareContractEcho> echoes = null;
			int echoType = ModContent.ProjectileType<NightmareContractEcho>();
			for (int i = 0; i < Main.maxProjectiles; i++)
			{
				Projectile p = Main.projectile[i];
				if (!p.active || p.owner != player.whoAmI || p.type != echoType)
					continue;

				if (p.ModProjectile is not NightmareContractEcho echo)
					continue;

				(echoes ??= new List<NightmareContractEcho>(MaxEchoes)).Add(echo);
				if (echoes.Count >= MaxEchoes)
					break;
			}

			if ((echoes is null || echoes.Count == 0) && afterimages.Count == 0)
				return;

			var snapshot = new List<DrawData>(drawInfo.DrawDataCache);
			Vector2 current = player.Center;

			if (echoes is not null)
			{
				for (int e = 0; e < echoes.Count; e++)
				{
					NightmareContractEcho echo = echoes[e];
					float fade = echo.Fade;
					if (fade <= 0f)
						continue;

					AddGhosts(ref drawInfo, snapshot, current, echo.Projectile.Center, EchoTint, 0.55f * fade);
				}
			}

			for (int i = 0; i < afterimages.Count; i++)
			{
				NightmareContractPlayer.AfterimagePoint point = afterimages[i];
				float t = 1f - point.Age / (float)NightmareContractPlayer.AfterimageLifetime;
				if (t <= 0f)
					continue;

				AddGhosts(ref drawInfo, snapshot, current, point.Position, MoveTint, 0.30f * t);
			}
		}

		private static void AddGhosts(ref PlayerDrawSet drawInfo, List<DrawData> snapshot,
			Vector2 current, Vector2 worldPosition, Color tintColor, float alpha)
		{
			if (alpha <= 0f)
				return;

			Vector2 offset = worldPosition - current;
			Color tint = tintColor * alpha;

			for (int j = 0; j < snapshot.Count; j++)
			{
				DrawData original = snapshot[j];
				if (original.texture is null)
					continue;

				DrawData ghost = original;
				ghost.position += offset;
				// 保留原部件的透明度差异，但不要把整体压暗
				ghost.color = tint * (0.60f + 0.40f * (original.color.A / 255f));
				drawInfo.DrawDataCache.Add(ghost);
			}
		}
	}
}
