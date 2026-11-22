using System.Collections.Generic;
using Luxcinder.Content.Players;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;

namespace Luxcinder.Content.Players
{
	/// <summary>
	/// 狂暴移动残影（2026-11-21，DxP）：
	/// 快照当前玩家的 DrawData，按 <see cref="BloodthirstyBladePlayer.Afterimages"/> 里的历史位置
	/// 复制红色残影；寿命由玩家状态控制，停步/退出狂暴后自然淡出。
	/// <para>做法照 <c>IceDaggerDashAfterimageLayer</c>：层内禁用 SpriteBatch，只往 DrawDataCache 排队。</para>
	/// </summary>
	public sealed class BloodthirstyAfterimageLayer : PlayerDrawLayer
	{
		public override Position GetDefaultPosition() => new AfterParent(PlayerDrawLayers.HeldItem);

		protected override void Draw(ref PlayerDrawSet drawInfo)
		{
			Player player = drawInfo.drawPlayer;
			var bp = player.GetModPlayer<BloodthirstyBladePlayer>();
			IReadOnlyList<BloodthirstyBladePlayer.AfterimagePoint> afterimages = bp.Afterimages;

			if (afterimages.Count == 0 || drawInfo.DrawDataCache.Count == 0)
				return;

			var snapshot = new List<DrawData>(drawInfo.DrawDataCache);
			Vector2 current = player.Center;

			for (int i = 0; i < afterimages.Count; i++)
			{
				BloodthirstyBladePlayer.AfterimagePoint point = afterimages[i];
				float t = 1f - point.Age / (float)BloodthirstyBladePlayer.AfterimageLifetime;
				if (t <= 0f)
					continue;

				Vector2 offset = point.Position - current;
				Color tint = new Color(215, 25, 35) * (0.32f * t);

				for (int j = 0; j < snapshot.Count; j++)
				{
					DrawData original = snapshot[j];
					if (original.texture is null)
						continue;

					DrawData ghost = original;
					ghost.position += offset;
					ghost.color = tint * (original.color.A / 255f);
					drawInfo.DrawDataCache.Add(ghost);
				}
			}
		}
	}
}
