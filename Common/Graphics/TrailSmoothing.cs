using System;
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
		private static readonly List<float> ArcDistances = new();
		private static readonly List<float> ScalarScratch = new();

		/// <summary>
		/// 拖尾头端收尖用的 0→1 缓动（GLSL 风格 edge 语义）：旧代码把 XNA 的
		/// <c>MathHelper.SmoothStep(0.94f, 1f, completion)</c> 当成 edge0/edge1 用，
		/// 实际它是在 0.94~1 之间插值，导致整条拖尾被恒定压窄到 ~40%~50%。
		/// </summary>
		public static float HeadEase(float edge, float completion)
			=> MathHelper.SmoothStep(0f, 1f, MathHelper.Clamp((completion - edge) / MathF.Max(0.0001f, 1f - edge), 0f, 1f));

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

		/// <summary>
		/// 把已经 Catmull-Rom 平滑过的折线按**弧长**均匀重采样（末尾可选补引导点）。
		/// <para>
		/// <see cref="Resample"/> 是按控制点参数均匀采样的：挥砍用 SmoothStep 末端减速时，控制点在刀尖处
		/// 越堆越密，completion→实际距离变成强非线性，头部收尖/着色器 along 特征被压成一团、甚至扭成折痕。
		/// 这里再按弧长均分，保证 completion 线性对应拖尾长度（头部收尖长度稳定、发丝/光纹间距均匀）。
		/// </para>
		/// </summary>
		public static void ResampleByArcLength(IReadOnlyList<Vector2> polyline, List<Vector2> output,
			int samples = 96, float leadLength = 2f)
		{
			output.Clear();
			if (polyline is null || polyline.Count < 2)
				return;

			ArcDistances.Clear();
			ArcDistances.Add(0f);
			float total = 0f;
			for (int i = 1; i < polyline.Count; i++)
			{
				total += Vector2.Distance(polyline[i - 1], polyline[i]);
				ArcDistances.Add(total);
			}

			if (total <= 0.0001f)
			{
				output.Add(polyline[0]);
				return;
			}

			samples = (int)MathHelper.Clamp(samples, 2, 256);
			int seg = 0;
			for (int i = 0; i <= samples; i++)
			{
				float target = total * (i / (float)samples);
				while (seg < polyline.Count - 2 && ArcDistances[seg + 1] < target)
					seg++;

				float segLength = ArcDistances[seg + 1] - ArcDistances[seg];
				float u = segLength > 0.0001f ? (target - ArcDistances[seg]) / segLength : 0f;
				output.Add(Vector2.Lerp(polyline[seg], polyline[seg + 1], u));
			}

			if (leadLength > 0f && output.Count >= 2)
			{
				Vector2 lead = output[^1] - output[^2];
				if (lead.LengthSquared() > 0.0001f)
					output.Add(output[^1] + Vector2.Normalize(lead) * leadLength);
			}
		}

		/// <summary>
		/// 把控制点上逐点记录的标量属性（如伪 3D 刀身深度 scale）按弧长比例插值到
		/// <see cref="ResampleByArcLength"/> 输出的一串等距点上。
		/// <paramref name="uniformPointCount"/> 是不含末尾引导点的弧长均分点数；
		/// 超出该数量的尾部输出（引导点）沿用最后一点的属性。
		/// </summary>
		public static void SampleScalarByArcFraction(IReadOnlyList<Vector2> control, IReadOnlyList<float> values,
			int outputCount, int uniformPointCount, List<float> output)
		{
			output.Clear();
			if (control is null || values is null || outputCount <= 0)
				return;

			Clean.Clear();
			ScalarScratch.Clear();
			int count = Math.Min(control.Count, values.Count);
			for (int i = 0; i < count; i++)
			{
				Vector2 p = control[i];
				if (!float.IsFinite(p.X) || !float.IsFinite(p.Y))
					continue;
				if (Clean.Count > 0 && Vector2.DistanceSquared(Clean[^1], p) < 0.01f)
					continue;
				Clean.Add(p);
				ScalarScratch.Add(values[i]);
			}

			if (Clean.Count == 0)
			{
				for (int i = 0; i < outputCount; i++)
					output.Add(0f);
				return;
			}

			if (Clean.Count == 1)
			{
				float only = ScalarScratch[0];
				for (int i = 0; i < outputCount; i++)
					output.Add(only);
				return;
			}

			ArcDistances.Clear();
			ArcDistances.Add(0f);
			float total = 0f;
			for (int i = 1; i < Clean.Count; i++)
			{
				total += Vector2.Distance(Clean[i - 1], Clean[i]);
				ArcDistances.Add(total);
			}

			int baseCount = Math.Clamp(uniformPointCount, 1, outputCount);
			int seg = 0;
			for (int i = 0; i < outputCount; i++)
			{
				float frac = baseCount > 1 ? Math.Min(i, baseCount - 1) / (float)(baseCount - 1) : 0f;
				if (total <= 0.0001f)
				{
					output.Add(ScalarScratch[0]);
					continue;
				}

				float target = total * frac;
				while (seg < Clean.Count - 2 && ArcDistances[seg + 1] < target)
					seg++;

				float segLength = ArcDistances[seg + 1] - ArcDistances[seg];
				float u = segLength > 0.0001f ? (target - ArcDistances[seg]) / segLength : 0f;
				output.Add(MathHelper.Lerp(ScalarScratch[seg], ScalarScratch[seg + 1], MathHelper.Clamp(u, 0f, 1f)));
			}
		}
	}
}
