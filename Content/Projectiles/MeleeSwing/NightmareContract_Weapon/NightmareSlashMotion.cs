using System;
using Microsoft.Xna.Framework;
using Terraria;

namespace Luxcinder.Content.Projectiles.MeleeSwing.NightmareContract_Weapon
{
	/// <summary>
	/// 噩梦契约挥砍的运动学（2026-12-12，DxP）：
	/// <list type="bullet">
	/// <item><b>单段</b>：一条压在瞄准方向上的伪 3D 横向弧（起手 → 横劈 → 收势）；</item>
	/// <item><b>两段（双刀 / 狂暴）</b>：横劈之后紧接一记上撩——从横劈的终点起，
	/// 沿同一弧反向由下往上扫，用压缩轴 + 缩放模拟第三维。</item>
	/// </list>
	/// <para>只负责“刀尖相对手位的偏移 / 缩放 / 是否处于伤害帧”，
	/// 主挥砍弹幕与 0.5 秒残影共用同一份数学，避免两边动作对不上。</para>
	/// </summary>
	public static class NightmareSlashMotion
	{
		/// <summary>武器整体绘制/判定缩放（2026-12-15 尺寸 +50%）。</summary>
		public const float BladeScale = 1.5f;

		/// <summary>握把贴图像素 (7,56) → 刀尖的贴图长度。</summary>
		public const float Reach = 71f * BladeScale;

		/// <summary>屏幕纵向扫掠压缩；1 = 正圆，越小越扁。</summary>
		public const float DepthTilt = 0.9f;

		/// <summary>靠近玩家时放大、远离时缩小的幅度。</summary>
		public const float DepthScale = 0.3f;

		/// <summary>刀身碰撞宽度（半宽）。</summary>
		public const float HitWidth = 16f * BladeScale;

		// 贴图局部轴向（握把 → 刀尖），用于绘制时把贴图转到 bladeRotation。
		public const float BladeAxisRight = -0.85f;
		public const float BladeAxisLeft = -(MathHelper.Pi + BladeAxisRight);

		private const float HorizontalStartDeg = -100f;
		private const float HorizontalEndDeg = 100f;
		private const float HorizontalPullDeg = 18f;

		// ===== 时间轴（按 30f 基准的归一化比例）=====
		public const float SingleWindupEnd = 4f / 30f;
		public const float SingleHorizEnd = SingleWindupEnd + 18f / 30f;

		public const float TwoWindupEnd = 4f / 30f;
		public const float TwoHorizEnd = TwoWindupEnd + 12f / 30f;
		public const float TwoVertEnd = TwoHorizEnd + 10f / 30f;

		/// <summary>某一帧的采样结果。</summary>
		public readonly struct Sample
		{
			public readonly Vector2 Offset;
			public readonly float Scale;
			public readonly bool Damaging;

			public Sample(Vector2 offset, float scale, bool damaging)
			{
				Offset = offset;
				Scale = scale;
				Damaging = damaging;
			}
		}

		/// <summary>
		/// 计算刀尖相对手位的偏移。
		/// </summary>
		/// <param name="t">0~1 的挥砍进度。</param>
		/// <param name="twoPhase">true = 横劈接竖劈（狂暴），false = 单段横劈。</param>
		/// <param name="baseRotation">弹幕 ai[0] 记录的瞄准角。</param>
		/// <param name="spriteDirection">朝向 ±1；只影响横劈下压方向。</param>
		public static Sample Evaluate(float t, bool twoPhase, float baseRotation, int spriteDirection)
		{
			float dir = spriteDirection >= 0 ? 1f : -1f;

			// 整条横劈相对瞄准方向朝屏幕下方压一点，视觉上才像“抡”而不是“平移”。
			float baseRot = baseRotation + MathHelper.ToRadians(24f) * dir;

			return twoPhase
				? EvaluateTwoPhase(t, baseRot)
				: EvaluateSingle(t, baseRot);
		}

		private static Sample EvaluateSingle(float t, float baseRot)
		{
			float start = MathHelper.ToRadians(HorizontalStartDeg);
			float end = MathHelper.ToRadians(HorizontalEndDeg);

			if (t < SingleWindupEnd)
			{
				float p = SingleWindupEnd <= 0f ? 1f : t / SingleWindupEnd;
				float theta = MathHelper.Lerp(
					MathHelper.ToRadians(HorizontalStartDeg - HorizontalPullDeg), start,
					MathHelper.SmoothStep(0f, 1f, p));
				return Horizontal(theta, baseRot, false);
			}

			if (t < SingleHorizEnd)
			{
				float p = (t - SingleWindupEnd) / (SingleHorizEnd - SingleWindupEnd);
				float theta = MathHelper.Lerp(start, end, MathHelper.SmoothStep(0f, 1f, p));
				return Horizontal(theta, baseRot, true);
			}

			return Horizontal(end, baseRot, false);
		}

		private static Sample EvaluateTwoPhase(float t, float baseRot)
		{
			float start = MathHelper.ToRadians(HorizontalStartDeg);
			float end = MathHelper.ToRadians(HorizontalEndDeg);

			if (t < TwoWindupEnd)
			{
				float p = TwoWindupEnd <= 0f ? 1f : t / TwoWindupEnd;
				float theta = MathHelper.Lerp(
					MathHelper.ToRadians(HorizontalStartDeg - HorizontalPullDeg), start,
					MathHelper.SmoothStep(0f, 1f, p));
				return Horizontal(theta, baseRot, false);
			}

			if (t < TwoHorizEnd)
			{
				float p = (t - TwoWindupEnd) / (TwoHorizEnd - TwoWindupEnd);
				float theta = MathHelper.Lerp(start, end, MathHelper.SmoothStep(0f, 1f, p));
				return Horizontal(theta, baseRot, true);
			}

			// 上撩：严格从横劈终点起，沿同一条弧反向扫回去（下 → 前 → 上）。
			if (t < TwoVertEnd)
			{
				float p = (t - TwoHorizEnd) / (TwoVertEnd - TwoHorizEnd);
				float theta = MathHelper.Lerp(end, start, MathHelper.SmoothStep(0f, 1f, p));
				return Horizontal(theta, baseRot, true);
			}

			return Horizontal(start, baseRot, false);
		}

		/// <summary>横劈：瞄准方向 × 屏幕下方的平面里扫。</summary>
		private static Sample Horizontal(float theta, float baseRot, bool damaging)
		{
			Vector2 forward = baseRot.ToRotationVector2();
			Vector2 side = forward.RotatedBy(MathHelper.PiOver2);
			if (side.Y < 0f)
				side = -side;

			float depth = MathF.Sin(theta);
			float scale = 1f + DepthScale * depth;
			float radius = Reach * scale;

			Vector2 offset = forward * (radius * MathF.Cos(theta))
				+ side * (radius * depth * DepthTilt);

			return new Sample(offset, scale, damaging);
		}
	}
}
