using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;

namespace Luxcinder.Content.Players
{
	/// <summary>
	/// 梦核碎片的四道「虚影」（2026-11-23）。
	/// <para>
	/// 做法照 <see cref="IceDaggerDashAfterimageLayer"/>：复制玩家本帧已经排好的 DrawData，
	/// 平移到左下 / 右下 / 右上 / 左上的槽位并染成红影。
	/// 哪个槽位在场、透明度多少，全由 <see cref="DreamcoreFragmentPlayer"/> 决定。
	/// </para>
	/// </summary>
	public sealed class DreamcorePhantomLayer : PlayerDrawLayer
	{
		/// <summary>视力表红房子的红。</summary>
		private static readonly Color PhantomTint = new(232, 66, 74);

		public override Position GetDefaultPosition() => new AfterParent(PlayerDrawLayers.Wings);

		protected override void Draw(ref PlayerDrawSet drawInfo)
		{
			Player player = drawInfo.drawPlayer;
			var mp = player.GetModPlayer<DreamcoreFragmentPlayer>();

			if (!mp.Equipped || player.dead || !player.active)
				return;

			if (drawInfo.DrawDataCache is null || drawInfo.DrawDataCache.Count == 0)
				return;

			bool anyVisible = false;
			for (int i = 0; i < DreamcoreFragmentPlayer.SlotCount; i++)
			{
				if (mp.SlotFade(i) > 0.02f)
				{
					anyVisible = true;
					break;
				}
			}

			if (!anyVisible)
				return;

			// 先快照，避免边加边遍历自己的缓存
			var snapshot = new List<DrawData>(drawInfo.DrawDataCache);
			float time = Main.GlobalTimeWrappedHourly;

			for (int i = 0; i < DreamcoreFragmentPlayer.SlotCount; i++)
			{
				float fade = mp.SlotFade(i);
				if (fade <= 0.02f)
					continue;

				Vector2 offset = mp.PhantomCenter(i) - player.Center;
				offset.Y += MathF.Sin(time * 2.2f + i * 1.7f) * 3f; // 轻微上下浮动

				float flicker = 0.85f + 0.15f * MathF.Sin(time * 7f + i * 2.1f);
				float alpha = 0.32f * fade * flicker;

				foreach (DrawData original in snapshot)
				{
					if (original.texture is null || original.texture.IsDisposed)
						continue;

					DrawData ghost = original;
					ghost.position = original.position + offset;
					ghost.color = PhantomTint * (alpha * (original.color.A / 255f));
					drawInfo.DrawDataCache.Add(ghost);
				}
			}
		}
	}
}
