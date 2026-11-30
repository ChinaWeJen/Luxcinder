using System;
using System.Collections.Generic;
using Luxcinder.Assets.Register;
using Luxcinder.Common.Diagnostics;
using Luxcinder.Common.Graphics.Vfx;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.Graphics.Effects;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Phantom
{
	/// <summary>
	/// 屏幕碎裂（2026-11-30，移植自 Phantom 的 <c>Core/Graphics/ScreenShatter</c>，去掉全部 Luminance 依赖）。
	/// <para>
	/// 流程：<c>FilterManager.EndCapture</c> 里抓一帧屏幕快照 → 把屏幕切成三角形碎片 →
	/// <c>Main.OnPostDraw</c> 里用裸设备 <c>DrawUserPrimitives</c> 把碎片按"每片自己的旋转/位移"画回去。
	/// </para>
	/// <para>
	/// 两种切法：① 以开裂点（通常是挨刀的目标）为圆心，把屏幕边界扇形切开再按面积细分到碎片预算（默认 48 片）；
	/// ② 给一组屏幕坐标切割线，用耳切三角化切开（"一刀把屏幕劈开"）。
	/// </para>
	/// <para>用法：<c>ScreenShatterSystem.CreateAtFocal(screenPos)</c> 或 <c>ScreenShatterSystem.CreateFromSlice(worldA, worldB)</c>。</para>
	/// </summary>
	public sealed class ScreenShatterSystem : ModSystem
	{
		/// <summary>碎屏音效（Nok 提供）：1.16s 玻璃碎裂，同时最多一层，新的盖掉旧的。</summary>
		private static readonly SoundStyle ShatterSound = new("Luxcinder/Assets/Sounds/Weapons/ScreenShatter")
		{
			Volume = 0.85f,
			PitchVariance = 0.06f,
			MaxInstances = 1,
			SoundLimitBehavior = SoundLimitBehavior.ReplaceOldest
		};

		/// <summary>一条切割线（世界坐标，内部会减 <see cref="Main.screenPosition"/>）。</summary>
		public readonly struct LineSegment(Vector2 start, Vector2 end)
		{
			public readonly Vector2 Start = start;
			public readonly Vector2 End = end;
		}

		private readonly struct Triangle(Vector2 a, Vector2 b, Vector2 c)
		{
			public readonly Vector2 A = a;
			public readonly Vector2 B = b;
			public readonly Vector2 C = c;
		}
		private sealed class Shard
		{
			public int Time;
			public int SlowDuration;
			public float RotationX, RotationY, RotationZ;
			public Vector3 RotationalAxis;
			public Vector2 ScreenCoord1, ScreenCoord2, ScreenCoord3;   // 归一化 0..1
			public Vector2 DrawPosition;
			public Vector2 Velocity;

			public void Update()
			{
				Time++;

				// 停滞期：碎片钉在原地，连旋转都不动，时间一到才真正炸开。
				// （0.3 秒 = 18 帧，由调用方的 slowDurationFrames 决定）
				if (Time <= SlowDuration)
				{
					Velocity *= 1.01f;   // 只悄悄攒一点点速度，松开的瞬间不至于软绵绵
					return;
				}

				float angularSpeed = MathHelper.Clamp(
					(Velocity.Length() - 0.112f) / (1f - 0.112f), 0f, 1f);

				RotationX += angularSpeed * RotationalAxis.X;
				RotationY += angularSpeed * RotationalAxis.Y;
				RotationZ += angularSpeed * RotationalAxis.Z;

				Velocity *= 1.3f;

				float push = MathHelper.Clamp((0.97f - Opacity) / (0.97f - 0.55f), 0f, 1f);
				DrawPosition += push * Velocity;
			}
		}

		private readonly struct ShatterVertex : IVertexType
		{
			public readonly Vector3 Position;
			public readonly Color Color;
			public readonly Vector3 Tex;
			public readonly Vector3 Normal;

			public ShatterVertex(Vector3 position, Color color, Vector3 tex, Vector3 normal)
			{
				Position = position;
				Color = color;
				Tex = tex;
				Normal = normal;
			}

			public static readonly VertexDeclaration Declaration = new(
				new VertexElement(0, VertexElementFormat.Vector3, VertexElementUsage.Position, 0),
				new VertexElement(12, VertexElementFormat.Color, VertexElementUsage.Color, 0),
				new VertexElement(16, VertexElementFormat.Vector3, VertexElementUsage.TextureCoordinate, 0),
				new VertexElement(28, VertexElementFormat.Vector3, VertexElementUsage.Normal, 0));

			public VertexDeclaration VertexDeclaration => Declaration;
		}

		private const int DefaultShardCount = 24;

		private static readonly List<Shard> _shards = [];
		private static RenderTarget2D _snapshot;
		private static bool _wantSnapshot;
		private static float _opacity;
		private static Vector2 _focalScreen = new(0.5f, 0.5f);
		private static LineSegment[] _manualLines;
		private static int _sliceUpdates = 1;
		private static int _slowDuration;
		private static int _shardBudget = DefaultShardCount;
		private static ScreenShatterSystem _self;
		private static int _warned;

		/// <summary>碎片整体不透明度（0 时不绘制）。</summary>
		public static float Opacity => _opacity;

		public override bool IsLoadingEnabled(Mod mod) => !Main.dedServ;

		public override void Load()
		{
			_self = this;
			Main.OnPostDraw += DrawShatter;
			On_FilterManager.EndCapture += EndCaptureHook;
		}

		public override void Unload()
		{
			Main.OnPostDraw -= DrawShatter;
			On_FilterManager.EndCapture -= EndCaptureHook;
			_shards.Clear();
			_snapshot = null;
		}

		public override void OnWorldUnload()
		{
			_shards.Clear();
			_opacity = 0f;
			_wantSnapshot = false;
			_manualLines = null;
			_shardBudget = DefaultShardCount;
		}

		/// <summary>
		/// 以屏幕坐标开裂点为中心径向碎裂（世界坐标请先减 <see cref="Main.screenPosition"/>）。
		/// <paramref name="shardCount"/> 是碎片预算，默认 <see cref="DefaultShardCount"/>；越大越碎。
		/// <paramref name="slowDurationFrames"/> 是碎片完全钉住不动的帧数（0.3 秒 = 18 帧）。
		/// </summary>
		public static void CreateAtFocal(Vector2 screenFocal, int sliceUpdatesPerFrame = 1,
			int slowDurationFrames = 0, int shardCount = DefaultShardCount)
		{
			_focalScreen = screenFocal;
			_manualLines = null;
			_wantSnapshot = true;
			_opacity = 1f;
			_sliceUpdates = Math.Max(1, sliceUpdatesPerFrame);
			_slowDuration = Math.Max(0, slowDurationFrames);
			_shardBudget = Math.Clamp(shardCount, 8, 400);
			PlayShatterSound(screenFocal);
		}

		/// <summary>沿一条世界坐标切痕把屏幕劈开（内部构造一条穿过两端点的切割线）。</summary>
		public static void CreateFromSlice(Vector2 worldA, Vector2 worldB, int sliceUpdatesPerFrame = 1, int slowDurationFrames = 6)
		{
			CreateFromSlices([new LineSegment(worldA, worldB)], sliceUpdatesPerFrame, slowDurationFrames);
		}

		/// <summary>给一组世界坐标切割线，用耳切三角化切开屏幕。</summary>
		public static void CreateFromSlices(LineSegment[] worldLines, int sliceUpdatesPerFrame = 1, int slowDurationFrames = 0)
		{
			if (worldLines is null || worldLines.Length == 0)
				return;

			_manualLines = worldLines;
			_wantSnapshot = true;
			_opacity = 1f;
			_sliceUpdates = Math.Max(1, sliceUpdatesPerFrame);
			_slowDuration = Math.Max(0, slowDurationFrames);
			_shardBudget = DefaultShardCount;
			PlayShatterSound((worldLines[0].Start + worldLines[0].End) * 0.5f - Main.screenPosition);
		}

		/// <summary>碎屏音效：只在客户端播；入参是屏幕坐标，转回世界坐标给 SoundEngine。</summary>
		private static void PlayShatterSound(Vector2 screenPos)
		{
			if (Main.dedServ)
				return;

			SoundEngine.PlaySound(ShatterSound, screenPos + Main.screenPosition);
		}

		private static void EndCaptureHook(On_FilterManager.orig_EndCapture orig, FilterManager self,
			RenderTarget2D finalTexture, RenderTarget2D screenTarget1, RenderTarget2D screenTarget2, Color clearColor)
		{
			orig(self, finalTexture, screenTarget1, screenTarget2, clearColor);

			if (!_wantSnapshot)
				return;

			_wantSnapshot = false;

			try
			{
				CaptureSnapshot(screenTarget1);
			}
			catch (Exception exception)
			{
				// 快照失败绝不能变成整局崩溃
				if (_warned < 5)
				{
					_warned++;
					_self?.Mod.Logger.Warn($"[ScreenShatter] 屏幕快照失败，本次跳过：{exception}");
				}
			}
		}

		private static void CaptureSnapshot(RenderTarget2D screenTarget1)
		{
			GraphicsDevice device = Main.instance.GraphicsDevice;
			Viewport oldViewport = device.Viewport;
			Rectangle oldScissor = device.ScissorRectangle;
			RenderTargetBinding[] oldTargets = device.GetRenderTargets();
			SpriteBatch batch = Main.spriteBatch;
			bool batchBegan = false;
			bool captured = false;

			try
			{
				// UX：快照必须和屏幕同尺寸，否则 UV 会错
				if (_snapshot is null || _snapshot.IsDisposed
					|| _snapshot.Width != screenTarget1.Width || _snapshot.Height != screenTarget1.Height)
				{
					_snapshot?.Dispose();
					_snapshot = new RenderTarget2D(device, screenTarget1.Width, screenTarget1.Height,
						false, SurfaceFormat.Color, DepthFormat.None);
				}

				device.SetRenderTarget(_snapshot);
				device.Clear(Color.Transparent);

				// 铁律：EndCapture 返回时批次必须是关闭状态（原版紧接着会自己 Begin）。
				// 探针报告「还有 Begin 没 End」时说明别的绘制路径漏开了批次，这一帧直接放弃快照，
				// 绝不拿 End() 去试探状态（那会在 hook 链上抛 End-without-Begin）。
				if (!SpriteBatchLeakProbe.BatchOpen)
				{
					batch.Begin(SpriteSortMode.Deferred, BlendState.Opaque, SamplerState.PointClamp,
						DepthStencilState.None, RasterizerState.CullNone);
					batchBegan = true;
					batch.Draw(screenTarget1, Vector2.Zero, Color.White);
					batch.End();
					batchBegan = false;
					captured = true;
				}
			}
			finally
			{
				if (batchBegan)
				{
					try { batch.End(); }
					catch { /* 已经在收尾，不能再抛 */ }
				}

				// AGENTS 铁律：切过 RT 必须同时还原 RT + Viewport + Scissor
				if (oldTargets.Length > 0)
					device.SetRenderTargets(oldTargets);
				else
					device.SetRenderTarget(null);

				device.Viewport = oldViewport;
				device.ScissorRectangle = oldScissor;
			}

			if (captured)
				BuildShards();
		}

		private static void BuildShards()
		{
			_shards.Clear();

			int width = _snapshot?.Width ?? Main.screenWidth;
			int height = _snapshot?.Height ?? Main.screenHeight;
			Vector2 size = new(width, height);

			if (_manualLines is null || _manualLines.Length == 0)
			{
				// ① 以开裂点（_focalScreen）为圆心：把屏幕边界按角度扇形切开，再按面积细分到碎片预算（默认 48 片）。
				//    焦点先夹进屏幕内 8%~92%，避免目标在屏幕外时扇形自交。
				Vector2 focal = new(
					MathHelper.Clamp(_focalScreen.X, size.X * 0.08f, size.X * 0.92f),
					MathHelper.Clamp(_focalScreen.Y, size.Y * 0.08f, size.Y * 0.92f));

				// 边界采样数跟碎片预算联动：预算小就少撒几个初始扇形，剩下的交给「切最大的一片」，
				// 否则 24 片会变成 20 片大扇形 + 2 片碎渣，大小很丑。
				int perEdge = Math.Clamp(_shardBudget / 8, 2, 8);
				List<Vector2> boundary = BuildScreenBoundary(focal, size, perEdge);
				for (int i = 0; i < boundary.Count; i++)
				{
					Vector2 b = boundary[i] / size;
					Vector2 c = boundary[(i + 1) % boundary.Count] / size;
					_shards.Add(NewShard(focal / size, b, c, size));
				}

				// 每次都切当前面积最大的一片：角落那几块大的会被优先打碎，整体大小更均匀。
				int guard = 0;
				while (_shards.Count <= _shardBudget && guard++ < 5000)
				{
					Shard largest = FindLargestShard();
					if (largest is null)
						break;

					SubdivideRadialTriangle(largest,
						Main.rand.NextFloat(0.15f, 0.44f), Main.rand.NextFloat(0.15f, 0.44f), size);
				}
			}
			else
			{
				// ② 手动切割线 + 耳切三角化
				Vector2 focalScreen = Vector2.Zero;
				foreach (LineSegment line in _manualLines)
					focalScreen += (line.Start + line.End) * 0.5f;
				focalScreen /= _manualLines.Length;
				focalScreen -= Main.screenPosition;
				_focalScreen = focalScreen;

				// 切割线要裁到真实屏幕矩形上：以前用「以焦点为中心、大小等于屏幕」的矩形，
				// 焦点不在正中时 UV 会整体偏移（碎片上的画面错位）。
				Rectangle lineArea = new(0, 0, width, height);
				List<Vector2> points = [];

				foreach (LineSegment line in _manualLines)
				{
					LineSegment reversed = new(line.End, line.Start);

					if (IntersectsLine(line, lineArea, out float x, out float y))
						points.Add(new Vector2(x, y));
					points.Add((line.Start + line.End) * 0.5f - Main.screenPosition);
					if (IntersectsLine(reversed, lineArea, out float x2, out float y2))
						points.Add(new Vector2(x2, y2));
				}

				points.Add(lineArea.TopLeft());
				points.Add(lineArea.TopRight());
				points.Add(lineArea.BottomRight());
				points.Add(lineArea.BottomLeft());

				foreach (EarClippingTriangulation.Tri triangle in EarClippingTriangulation.GenerateMesh(points))
				{
					Vector2 a = triangle.A / lineArea.Size();
					Vector2 b = triangle.B / lineArea.Size();
					Vector2 c = triangle.C / lineArea.Size();
					_shards.Add(NewShard(a, b, c, size));
				}
			}
		}

		private static Shard NewShard(Vector2 a, Vector2 b, Vector2 c, Vector2 screenSize)
		{
			Vector2 centroid = (a + b + c) / 3f;
			Vector2 drawPos = centroid * screenSize;
			return new Shard
			{
				ScreenCoord1 = a,
				ScreenCoord2 = b,
				ScreenCoord3 = c,
				DrawPosition = drawPos,
				Velocity = (drawPos - _focalScreen).SafeNormalize(Vector2.UnitY) * Main.rand.NextFloat(40f, 50f),
				RotationalAxis = new Vector3(
					Main.rand.NextFloatDirection() * 0.06f,
					Main.rand.NextFloatDirection() * 0.06f,
					Main.rand.NextFloatDirection() * 0.03f),
				SlowDuration = _slowDuration,
			};
		}

		/// <summary>
		/// 沿屏幕矩形四条边均匀取点，再按「绕开裂点的角度」排序。
		/// 矩形是凸的、开裂点在内部，所以这个环的扇形三角化正好铺满整屏，不会留下没碎的死角。
		/// </summary>
		private static List<Vector2> BuildScreenBoundary(Vector2 focal, Vector2 size, int perEdge)
		{
			List<Vector2> points = new(Math.Max(perEdge, 1) * 4);
			for (int i = 0; i < perEdge; i++)
			{
				float t = i / (float)perEdge;
				points.Add(new Vector2(size.X * t, 0f));              // 上边
				points.Add(new Vector2(size.X, size.Y * t));          // 右边
				points.Add(new Vector2(size.X * (1f - t), size.Y));   // 下边
				points.Add(new Vector2(0f, size.Y * (1f - t)));       // 左边
			}

			points.Sort((p1, p2) =>
				MathF.Atan2(p1.Y - focal.Y, p1.X - focal.X)
					.CompareTo(MathF.Atan2(p2.Y - focal.Y, p2.X - focal.X)));
			return points;
		}

		/// <summary>找出当前面积最大的一片（归一化坐标里的叉积，只比大小，不需要除以 2）。</summary>
		private static Shard FindLargestShard()
		{
			Shard best = null;
			float bestArea = -1f;
			foreach (Shard shard in _shards)
			{
				float area = MathF.Abs(
					(shard.ScreenCoord2.X - shard.ScreenCoord1.X) * (shard.ScreenCoord3.Y - shard.ScreenCoord1.Y)
					- (shard.ScreenCoord3.X - shard.ScreenCoord1.X) * (shard.ScreenCoord2.Y - shard.ScreenCoord1.Y));
				if (area > bestArea)
				{
					bestArea = area;
					best = shard;
				}
			}

			return best;
		}

		private static void SubdivideRadialTriangle(Shard shard, float firstBreak, float secondBreak, Vector2 size)
		{
			_shards.Remove(shard);

			Vector2 center = shard.ScreenCoord1;
			Vector2 left = shard.ScreenCoord2;
			Vector2 right = shard.ScreenCoord3;

			Vector2 breakLeft = Vector2.Lerp(center, left, firstBreak);
			Vector2 breakRight = Vector2.Lerp(center, right, secondBreak);

			_shards.Add(NewShard(center, breakLeft, breakRight, size));
			_shards.Add(NewShard(right, left, breakLeft, size));
			_shards.Add(NewShard(right, breakLeft, breakRight, size));
		}

		private static bool IntersectsLine(LineSegment line, Rectangle rect, out float hitX, out float hitY)
		{
			float x1 = line.Start.X - Main.screenPosition.X;
			float y1 = line.Start.Y - Main.screenPosition.Y;
			float x2 = line.End.X - Main.screenPosition.X;
			float y2 = line.End.Y - Main.screenPosition.Y;
			float xMin = Math.Min(x1, x2), xMax = Math.Max(x1, x2);
			float yMin = Math.Min(y1, y2), yMax = Math.Max(y1, y2);

			if (xMax < rect.Left || xMin > rect.Right || yMax < rect.Top || yMin > rect.Bottom)
			{
				hitX = 0f;
				hitY = 0f;
				return false;
			}

			if (x1 == x2)
			{
				hitX = x1;
				hitY = Math.Clamp(y1, rect.Top, rect.Bottom);
				return true;
			}

			float slope = (y2 - y1) / (x2 - x1);
			float yLeft = slope * (rect.Left - x1) + y1;
			float yRight = slope * (rect.Right - x1) + y1;
			float xTop = (rect.Top - y1) / slope + x1;
			float xBottom = (rect.Bottom - y1) / slope + x1;

			if ((y1 <= yLeft && yLeft <= y2 || y2 <= yLeft && yLeft <= y1) && rect.Top <= yLeft && yLeft <= rect.Bottom)
			{
				hitX = rect.Left;
				hitY = yLeft;
				return true;
			}
			if ((y1 <= yRight && yRight <= y2 || y2 <= yRight && yRight <= y1) && rect.Top <= yRight && yRight <= rect.Bottom)
			{
				hitX = rect.Right;
				hitY = yRight;
				return true;
			}
			if ((x1 <= xTop && xTop <= x2 || x2 <= xTop && xTop <= x1) && rect.Left <= xTop && xTop <= rect.Right)
			{
				hitX = xTop;
				hitY = rect.Top;
				return true;
			}
			if ((x1 <= xBottom && xBottom <= x2 || x2 <= xBottom && xBottom <= x1) && rect.Left <= xBottom && xBottom <= rect.Right)
			{
				hitX = xBottom;
				hitY = rect.Bottom;
				return true;
			}

			hitX = 0f;
			hitY = 0f;
			return false;
		}

		private static void DrawShatter(GameTime gameTime)
		{
			if (_opacity <= 0.0001f || _shards.Count == 0)
				return;

			Effect effect = LuxShader.ScreenShatterShard;
			if (effect is null || effect.IsDisposed || _snapshot is null || _snapshot.IsDisposed)
				return;

			GraphicsDevice device = Main.instance.GraphicsDevice;
			Vector3 screenArea = new(device.Viewport.Width, device.Viewport.Height, 1f);
			Color shardColor = Color.White * MathF.Pow(_opacity, 0.56f);

			List<ShatterVertex> vertices = new(_shards.Count * 3);
			foreach (Shard shard in _shards)
			{
				Vector3 a = new(shard.ScreenCoord1, 0f);
				Vector3 b = new(shard.ScreenCoord2, 0f);
				Vector3 c = new(shard.ScreenCoord3, 0f);

				Matrix rotation = Matrix.CreateRotationX(shard.RotationX)
					* Matrix.CreateRotationY(shard.RotationY)
					* Matrix.CreateRotationZ(shard.RotationZ);

				a = Vector3.Transform(a, rotation);
				b = Vector3.Transform(b, rotation);
				c = Vector3.Transform(c, rotation);
				a.Z = 0f;
				b.Z = 0f;
				c.Z = 0f;

				Vector3 center = (a + b + c) / 3f;
				Vector3 offset = new(shard.DrawPosition, 0f);

				Vector3 pa = (a - center) * screenArea + offset;
				Vector3 pb = (b - center) * screenArea + offset;
				Vector3 pc = (c - center) * screenArea + offset;

				vertices.Add(new ShatterVertex(pa, shardColor, new Vector3(shard.ScreenCoord1, 0f), Vector3.UnitX));
				vertices.Add(new ShatterVertex(pb, shardColor, new Vector3(shard.ScreenCoord2, 0f), Vector3.UnitY));
				vertices.Add(new ShatterVertex(pc, shardColor, new Vector3(shard.ScreenCoord3, 0f), Vector3.UnitZ));
			}

			if (vertices.Count == 0)
				return;

			float zoomScale = (MathHelper.SmoothStep(0f, 1f, 1f - _opacity) * 3f + 1f);
			float halfW = device.Viewport.Width * 0.5f;
			float halfH = device.Viewport.Height * 0.5f;

			Matrix projection = Matrix.CreateOrthographicOffCenter(0f, device.Viewport.Width, device.Viewport.Height, 0f, 0f, 1f);
			Matrix scaleAboutCenter = Matrix.CreateTranslation(-halfW, -halfH, 0f)
				* Matrix.CreateScale(zoomScale, zoomScale, 1f)
				* Matrix.CreateTranslation(halfW, halfH, 0f);

			float distortion = MathHelper.Clamp((_opacity - 0.5f) / (1f - 0.5f), 0f, 1f) * 0.2f;

			using (new VfxDeviceState(device, false))
			{
				device.RasterizerState = RasterizerState.CullNone;
				device.BlendState = BlendState.AlphaBlend;
				device.DepthStencilState = DepthStencilState.None;
				device.Textures[1] = _snapshot;
				device.SamplerStates[1] = SamplerState.PointWrap;

				effect.Parameters["uWorldViewProjection"]?.SetValue(scaleAboutCenter * projection);
				effect.Parameters["uDistortion"]?.SetValue(distortion);
				effect.CurrentTechnique.Passes[0].Apply();

				device.DrawUserPrimitives(PrimitiveType.TriangleList, vertices.ToArray(), 0, _shards.Count);

				Main.pixelShader.CurrentTechnique.Passes[0].Apply();
			}

			for (int i = 0; i < _sliceUpdates; i++)
			{
				foreach (Shard shard in _shards)
					shard.Update();

				_opacity *= 0.993f;
				if (_opacity <= 0.05f)
				{
					_shards.Clear();
					_opacity = 0f;
					break;
				}
			}
		}
	}

	/// <summary>耳切三角化（移植自 Phantom，纯算法无依赖）：给一圈点生成三角形网格。</summary>
	internal static class EarClippingTriangulation
	{
		internal readonly record struct Tri(Vector2 A, Vector2 B, Vector2 C);

		public static List<Tri> GenerateMesh(List<Vector2> points)
		{
			List<Tri> triangles = [];
			List<Vector2> sorted = SortPoints(points);

			while (sorted.Count >= 3)
			{
				int index = FindEar(sorted);
				if (index == -1)
					break;

				Vector2 p1 = sorted[index];
				Vector2 p2 = sorted[(index + 1) % sorted.Count];
				Vector2 p3 = sorted[(index + 2) % sorted.Count];

				triangles.Add(new Tri(p1, p2, p3));
				sorted.RemoveAt((index + 1) % sorted.Count);
			}

			return triangles;
		}

		private static List<Vector2> SortPoints(List<Vector2> points)
		{
			Vector2 centroid = GetCentroid(points);
			points.Sort((p1, p2) =>
			{
				float a1 = MathF.Atan2(p1.Y - centroid.Y, p1.X - centroid.X);
				float a2 = MathF.Atan2(p2.Y - centroid.Y, p2.X - centroid.X);
				return a1.CompareTo(a2);
			});
			return points;
		}

		private static Vector2 GetCentroid(List<Vector2> points)
		{
			float totalX = 0f;
			float totalY = 0f;
			foreach (Vector2 point in points)
			{
				totalX += point.X;
				totalY += point.Y;
			}

			return new Vector2(totalX / points.Count, totalY / points.Count);
		}

		private static int FindEar(List<Vector2> points)
		{
			int count = points.Count;
			for (int i = 0; i < count; i++)
			{
				Vector2 p1 = points[i];
				Vector2 p2 = points[(i + 1) % count];
				Vector2 p3 = points[(i + 2) % count];

				if (IsEar(p1, p2, p3, points))
					return (i + 1) % count;
			}

			return -1;
		}

		private static bool IsEar(Vector2 p1, Vector2 p2, Vector2 p3, List<Vector2> points)
		{
			foreach (Vector2 point in points)
			{
				if (point.Equals(p1) || point.Equals(p2) || point.Equals(p3))
					continue;

				if (IsPointInTriangle(point, p1, p2, p3))
					return false;
			}

			return true;
		}

		private static bool IsPointInTriangle(Vector2 point, Vector2 p1, Vector2 p2, Vector2 p3)
		{
			float d1 = Sign(point, p1, p2);
			float d2 = Sign(point, p2, p3);
			float d3 = Sign(point, p3, p1);

			bool hasNegative = d1 < 0f || d2 < 0f || d3 < 0f;
			bool hasPositive = d1 > 0f || d2 > 0f || d3 > 0f;

			return !(hasNegative && hasPositive);
		}

		private static float Sign(Vector2 p1, Vector2 p2, Vector2 p3)
			=> (p1.X - p3.X) * (p2.Y - p3.Y) - (p2.X - p3.X) * (p1.Y - p3.Y);
	}
}
