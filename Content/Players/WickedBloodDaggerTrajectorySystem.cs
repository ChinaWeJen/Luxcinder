using Luxcinder.Assets.Register;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Content.Players
{
	/// <summary>
	/// 一颗颗白色半透明小圆点串成的虚线
	/// 距离与高度都吃 <see cref="WickedBloodDaggerPlayer.GetPounceParameters"/>，与实际起跳完全同源。
	/// </summary>
	public sealed class WickedBloodDaggerTrajectorySystem : ModSystem
	{
		private const int FrameStep = 2;      // 每 2 帧一个点（满距离约 30 点）
		private const float StartSize = 7f;   // 起点圆点直径
		private const float EndSize = 4f;     // 末端圆点直径
		private const float LandingSize = 13f;

		public override void PostDrawTiles()
		{
			if (Main.dedServ || Main.gameMenu)
				return;

			Player player = Main.LocalPlayer;
			var bp = player.GetModPlayer<WickedBloodDaggerPlayer>();
			if (bp.Phase != WickedBloodDaggerPlayer.MadnessPhase.Ready || !bp.HoldingDagger)
				return;

			Texture2D dot = ProceduralNoises.SoftBloomCircleAdditive;
			if (dot is null || dot.IsDisposed)
				return;

			float dir = Main.MouseWorld.X >= player.Center.X ? 1f : -1f;
			float upTiles = (player.Center.Y - Main.MouseWorld.Y) / 16f;
			WickedBloodDaggerPlayer.GetPounceParameters(bp.PounceCharge, upTiles,
				out float distance, out float apex, out int frames);

			float speedX = distance / frames;
			float jump = -4f * apex / frames;
			float gravity = -2f * jump / frames;

			Vector2 start = player.Center;
			Vector2 origin = dot.Size() * 0.5f;

			Main.spriteBatch.Begin(
				SpriteSortMode.Immediate,
				BlendState.Additive,
				SamplerState.LinearWrap,
				DepthStencilState.None,
				RasterizerState.CullNone,
				null,
				Main.GameViewMatrix.TransformationMatrix);

			try
			{
				Vector2 landing = start;

				for (int f = FrameStep; f <= frames; f += FrameStep)
				{
					float t = f;
					Vector2 point = start + new Vector2(
						dir * speedX * t,
						jump * t + 0.5f * gravity * t * t);

					float progress = f / (float)frames;
					float alpha = 0.55f * (1f - 0.45f * progress);
					float size = MathHelper.Lerp(StartSize, EndSize, progress);
					Vector2 pos = point - Main.screenPosition;

					// 柔光 + 实芯，两层都是同一颗圆点
					Main.spriteBatch.Draw(dot, pos, null, Color.White * (alpha * 0.30f), 0f, origin,
						size * 2.1f / dot.Width, SpriteEffects.None, 0f);
					Main.spriteBatch.Draw(dot, pos, null, Color.White * alpha, 0f, origin,
						size / dot.Width, SpriteEffects.None, 0f);

					landing = point;
				}

				// 落点：一颗稍大的点
				Main.spriteBatch.Draw(dot, landing - Main.screenPosition, null, Color.White * 0.6f,
					0f, origin, LandingSize / dot.Width, SpriteEffects.None, 0f);
			}
			finally
			{
				Main.spriteBatch.End();
			}
		}
	}
}
