using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace Luxcinder.Common.Graphics
{
	/// <summary>
	/// 把逐帧记录的稀疏拖尾控制点用 Catmull-Rom 曲线重采样成平滑折线，
	/// 解决挥砍/旋转类拖尾因控制点太少（几帧～十几帧）而出现折角的问题。
	/// <para>
	/// 同时会在末尾补一个沿切线方向的引导点：<see cref="LuxTrailBridge"/> / LuxSR 的
	/// LuxTrailBatch 会把最后一个顶点对放在倒数第二个控制点上，不补的话拖尾头会短一截。
	/// </para>
	/// </summary>
	public static class TrailSmoothing
	{
		private static readonly List<Vector2> Clean = new();

		public static void Resample(IReadOnlyList<Vector2> control, List<Vector2> output, int samples = 48,
			float leadLength = 2f)
		{
			output.Clear();
			Clean.Clear();

			if (control is null)
				return;

			for (int i = 0; i < control.Count; i++)
			{
				Vector2 p = control[i];
				if (!float.IsFinite(p.X) || !float.IsFinite(p.Y))
					continue;

				if (Clean.Count > 0 && Vector2.DistanceSquared(Clean[^1], p) < 0.01f)
					continue;

				Clean.Add(p);
			}

			if (Clean.Count < 2)
				return;

			samples = (int)MathHelper.Clamp(samples, 2, 128);

			if (Clean.Count == 2)
			{
				for (int i = 0; i <= samples; i++)
					output.Add(Vector2.Lerp(Clean[0], Clean[1], i / (float)samples));
			}
			else
			{
				int segments = Clean.Count - 1;
				for (int i = 0; i <= samples; i++)
				{
					float f = i / (float)samples * segments;
					int seg = (int)f;
					if (seg >= segments)
						seg = segments - 1;
					float u = f - seg;

					Vector2 p1 = Clean[seg];
					Vector2 p2 = Clean[seg + 1];
					Vector2 p0 = seg > 0 ? Clean[seg - 1] : p1 * 2f - p2;
					Vector2 p3 = seg + 2 < Clean.Count ? Clean[seg + 2] : p2 * 2f - p1;

					float u2 = u * u;
					float u3 = u2 * u;
					Vector2 p = 0.5f * (2f * p1 + (-p0 + p2) * u
						+ (2f * p0 - 5f * p1 + 4f * p2 - p3) * u2
						+ (-p0 + 3f * p1 - 3f * p2 + p3) * u3);
					output.Add(p);
				}
			}

			if (leadLength > 0f && output.Count >= 2)
			{
				Vector2 lead = output[^1] - output[^2];
				if (lead.LengthSquared() > 0.0001f)
					output.Add(output[^1] + Vector2.Normalize(lead) * leadLength);
			}
		}
	}
}
