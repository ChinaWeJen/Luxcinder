using Luxcinder.Assets.Register;
using Luxcinder.Common.Graphics;
using Luxcinder.Common.Graphics.Particles;
using Luxcinder.Common.Graphics.Vfx;
using Terraria.ModLoader;

namespace Luxcinder.Systems.Vowrose
{
	public sealed partial class VowroseAuraSystem
	{
		public override void PostDrawTiles()
		{
			if (Main.dedServ || Main.gameMenu)
				return;

			// 与 IceDaggerThrown.RenderPixelated 同配方：LuxPrimitiveTrail + RingTrail 闭合成环，零粒子
			Effect eff = LuxShader.RingTrail;
			if (eff == null || eff.IsDisposed)
				eff = LuxShader.MaliceTrail;
			if (eff == null || eff.IsDisposed)
				return;
			Texture2D noise = ProceduralNoises.TurbulentNoise;
			if (noise == null || noise.IsDisposed)
				noise = TextureCache.Get("Luxcinder/Assets/Textures/SoftNoise");
			if (noise == null || noise.IsDisposed)
				noise = Terraria.GameContent.TextureAssets.MagicPixel.Value;

			// 只要有人佩戴就开批：双圈吃 vanity 隐藏，靶心不吃（靶心是必须看得见的战斗标记）
			bool wearingAnyone = false;
			foreach (Player player in Main.ActivePlayers)
			{
				if (player.dead || !VowroseAuraRules.IsWearing(player))
					continue;
				wearingAnyone = true;
				break;
			}
			if (!wearingAnyone)
				return;

			// 注意：PostDrawTiles 进场时 vanilla 批为关闭状态（client.log 实证），直接 Begin，禁止 EnterShaderArea 的 End+Begin
			// LinearWrap：trail 噪声照常 wrap
			Main.spriteBatch.Begin(
				SpriteSortMode.Immediate,
				BlendState.Additive,
				SamplerState.LinearWrap,
				Microsoft.Xna.Framework.Graphics.DepthStencilState.None,
				Microsoft.Xna.Framework.Graphics.RasterizerState.CullNone,
				null,
				Main.GameViewMatrix.TransformationMatrix);
			try
			{
				foreach (Player player in Main.ActivePlayers)
				{
					if (player.dead || !VowroseAuraRules.IsWearing(player))
						continue;

					var vp = player.GetModPlayer<VowrosePlayer>();
					if (vp.VanityHidden)
						continue;
					VowroseAuraPalette.GetColors(VowroseAuraRules.GetClass(player), out Color outerColor, out Color innerColor);

					float cull = MathF.Max(vp.OuterRadiusPx, 900f);
					Vector2 pos = player.Center - Main.screenPosition;
					if (pos.X < -cull || pos.X > Main.screenWidth + cull || pos.Y < -cull || pos.Y > Main.screenHeight + cull)
						continue;

					// 双盘渐变层：贴圈光带（外盘占半径 40%、内盘 32%，带内环缘亮→内缘灭，带外全透）；
					// 颜色各吃各圈的职业色。花纹玻璃彩绘版已撤；全盘坡版被"渐变太广"推翻。
					// 可调：band 常量 VowroseBandOuter/Inner（ProceduralNoises），浓度在下两处 0.26f（2026-11-13 加大30%）
					Texture2D discOuter = ProceduralNoises.VowroseDiscOuter;
					Texture2D discInner = ProceduralNoises.VowroseDiscInner;
					if (discOuter != null && !discOuter.IsDisposed)
					{
						float discScale = vp.OuterRadiusPx * 2f / discOuter.Width;
						Vector2 discOrigin = discOuter.Size() * 0.5f;
						Main.spriteBatch.Draw(discOuter, player.Center - Main.screenPosition, null,
							TintForAdditive(outerColor, 0.26f), 0f, discOrigin, discScale, SpriteEffects.None, 0);
					}
					if (discInner != null && !discInner.IsDisposed)
					{
						float discScale = vp.InnerRadiusPx * 2f / discInner.Width;
						Vector2 discOrigin = discInner.Size() * 0.5f;
						Main.spriteBatch.Draw(discInner, player.Center - Main.screenPosition, null,
							TintForAdditive(innerColor, 0.26f), 0f, discOrigin, discScale, SpriteEffects.None, 0);
					}

					// 流动感：Phantom 幽花对话框同款行波细环（外盘顺行、内盘逆行，只此层随时间动）
					DrawBandWaves(player.Center, vp.OuterRadiusPx, ProceduralNoises.VowroseBandOuter, outerColor, 1f);
					DrawBandWaves(player.Center, vp.InnerRadiusPx, ProceduralNoises.VowroseBandInner, innerColor, -1f);

					DrawTrailRing(player.Center, vp.OuterRadiusPx, outerColor, eff, noise);
					DrawTrailRing(player.Center, vp.InnerRadiusPx, innerColor, eff, noise);
				}

				DrawBullseyes();
				DrawOathDodgeGlow();
				DrawInspectEqualizer();
			}
			finally
			{
				// 画完收批即可；vanilla 后续自行开启自己的批（与 RuinsRestorationVisualSystem 同收尾惯例）
				Main.spriteBatch.End();
			}
		}

		/// <summary>
		/// 靶心绘制（远程小圈机制）：软晕 + 两圈同心锐环 + 白芯 + 4 根慢转刻度。
		/// 批次由 <see cref="PostDrawTiles"/> 统一开好（Additive + LinearWrap + GameViewMatrix），这里直接用世界坐标减屏偏。
		/// 颜色吃远程职业的内圈庇护色（源灵金系），不吃场景光。
		/// </summary>
		private static void DrawBullseyes()
		{
			Texture2D mp = ProceduralNoises.PixelationNoise;
			if (mp is null || mp.IsDisposed)
				return;

			VowroseAuraPalette.GetColors(VowroseClass.Ranged, out _, out Color color);
			Texture2D bloom = ProceduralNoises.SoftBloomCircle;
			float time = Main.GlobalTimeWrappedHourly;

			foreach (NPC npc in Main.ActiveNPCs)
			{
				if (!npc.active || npc.life <= 0)
					continue;

				VowroseGNPC gnpc = npc.GetGlobalNPC<VowroseGNPC>();
				if (!gnpc.BullseyeActive)
					continue;

				Vector2 screen = npc.Center + gnpc.BullseyeOffset - Main.screenPosition;
				if (screen.X < -80f || screen.X > Main.screenWidth + 80f || screen.Y < -80f || screen.Y > Main.screenHeight + 80f)
					continue;

				float pulse = 1f + MathF.Sin(time * 6.2f) * 0.07f;
				Color rimColor = TintForAdditive(color, 0.80f);
				Color innerColor = TintForAdditive(Color.Lerp(color, Color.White, 0.55f), 0.60f);

				if (bloom is not null && !bloom.IsDisposed)
				{
					float haloScale = 26f * pulse / bloom.Width;
					Main.spriteBatch.Draw(bloom, screen, null, TintForAdditive(color, 0.28f), 0f,
						bloom.Size() * 0.5f, haloScale, SpriteEffects.None, 0f);
					float coreScale = 7f * pulse / bloom.Width;
					Main.spriteBatch.Draw(bloom, screen, null, TintForAdditive(Color.White, 0.55f), 0f,
						bloom.Size() * 0.5f, coreScale, SpriteEffects.None, 0f);
				}

				DrawSegmentCircle(mp, screen, 14f * pulse, rimColor, 56, 1.8f);
				DrawSegmentCircle(mp, screen, 7.5f * pulse, innerColor, 40, 1.4f);

				// 4 根慢转刻度：转起来才像"活的准星"
				for (int i = 0; i < 4; i++)
				{
					Vector2 dir = (time * 1.6f + MathHelper.TwoPi * i / 4f).ToRotationVector2();
					Vector2 a = screen + dir * (15.5f * pulse);
					Vector2 b = screen + dir * (20.5f * pulse);
					Vector2 diff = b - a;
					if (diff.LengthSquared() < 0.01f)
						continue;
					Main.spriteBatch.Draw(mp, a, null, TintForAdditive(color, 0.55f), diff.ToRotation(),
						Vector2.Zero, new Vector2(diff.Length(), 1.6f), SpriteEffects.None, 0f);
				}
			}
		}

		/// <summary>用 1×1 噪声贴图逐段拉伸拼圆的细环（与 DrawBandWaves 同手法，整数段保证闭合无缝）。</summary>
		private static void DrawSegmentCircle(Texture2D mp, Vector2 center, float radius, Color color, int segments, float thickness)
		{
			Vector2 prev = center + new Vector2(radius, 0f);
			for (int s = 1; s <= segments; s++)
			{
				Vector2 point = center + (MathHelper.TwoPi * s / segments).ToRotationVector2() * radius;
				Vector2 diff = point - prev;
				float len = diff.Length();
				if (len > 0.01f)
				{
					Main.spriteBatch.Draw(mp, prev, null, color, diff.ToRotation(), Vector2.Zero,
						new Vector2(len * 1.08f, thickness), SpriteEffects.None, 0f);
				}
				prev = point;
			}
		}

		/// <summary>光尘：整条圈线随机角度出生，往圈内飘（径向向内）+ 微上浮，由 ShinyOrbParticle 自带缩小/褪色；
		/// 寿命按带内行程放长（外圈 60~110 tick ≈ 100~300px，够飘进光带）。</summary>
		private static void EmitRingDust(Vector2 center, float radiusPx, Color color, float chance, float speedScale)
		{
			if (Main.rand.NextFloat() > chance)
				return;
			Vector2 dir = Main.rand.NextFloat(MathHelper.TwoPi).ToRotationVector2();
			Vector2 pos = center + dir * radiusPx;
			Vector2 vel = -dir * Main.rand.NextFloat(0.8f, 1.6f) * speedScale;
			vel.Y -= 0.4f;
			new ShinyOrbParticle(pos, vel, color, Main.rand.Next(60, 110), Main.rand.NextFloat(0.32f, 0.58f)).Spawn();
		}

		/// <summary>Phantom Boss 氛围同款小方块光尘（UISystem.UpdatePhantaAtmosphere 移植成环形出生）：
		/// 圈线出生往圈内飘 + 上浮，MagicPixel 2~6px 实心小方块、恒速、双色随机交替、末 30% 渐隐。</summary>
		private static void EmitRingSquares(Vector2 center, float radiusPx, Color colorA, Color colorB, float chance)
		{
			if (Main.rand.NextFloat() > chance)
				return;
			Vector2 dir = Main.rand.NextFloat(MathHelper.TwoPi).ToRotationVector2();
			Vector2 pos = center + dir * radiusPx;
			Vector2 vel = -dir * Main.rand.NextFloat(1.0f, 2.0f);
			vel.Y -= Main.rand.NextFloat(0.4f, 1.0f);
			Color c = Main.rand.NextBool() ? colorA : colorB;
			new PhantomSquareParticle(pos, vel, c, Main.rand.Next(120, 200), Main.rand.NextFloat(2f, 6f)).Spawn();
		}

		/// <summary>
		/// Phantom 幽花对话框同款行波（SkillDialoguePanel.DrawBackground 415-445 移植成环形版）：
		/// 光带内 4 条同心细环，正弦波沿环向行进（整数波/环保证闭合无缝）、振幅与亮度随相位呼吸；
		/// 逐段画 1×1 白点拉伸细矩形拼接（MagicPixel 手法，用 PixelationNoise 替代）。
		/// 圈线与环缘晕保持静止冻结，仅此层随时间流动（DxP 2026-11-12 要求）。
		/// </summary>
		private static void DrawBandWaves(Vector2 center, float radiusPx, float bandFrac, Color discColor, float dir)
		{
			Texture2D mp = ProceduralNoises.PixelationNoise;
			if (mp == null || mp.IsDisposed)
				return;

			float stop = 1f - bandFrac;
			float phase = Main.GlobalTimeWrappedHourly * 1.08f * dir; // Phantom: _wavePhase += 0.018f/tick ≈ 1.08 rad/s
			const int bands = 4;
			const float wavesPerRing = 3f; // 必须整数：非整数波在环闭合处穿帮（Phantom 面板是 1.2 波，环形必须取整）

			for (int i = 0; i < bands; i++)
			{
				float tBand = (i + 0.75f) / bands;
				float baseRho = (stop + bandFrac * tBand) * radiusPx;
				float ampBase = radiusPx * 0.008f; // 外盘≈6px、内盘≈3px（Phantom 3~5px 的等比放大）
				float amp = ampBase + MathF.Sin((phase + tBand * 1.57f) * 2f) * ampBase * 0.4f;
				int segs = (int)Math.Clamp(MathHelper.TwoPi * baseRho / 40f, 48f, 128f);
				float waveAlpha = MathF.Sin(phase + tBand * 1.57f) * 0.5f + 0.5f;
				Color waveColor = TintForAdditive(discColor, 0.08f + 0.10f * waveAlpha);

				float rho0 = baseRho + MathF.Sin(phase * 2f + tBand * 6.28f) * amp;
				Vector2 prev = center + Vector2.UnitX * rho0;
				for (int s = 1; s <= segs; s++)
				{
					float theta = MathHelper.TwoPi * s / segs;
					float rho = baseRho + MathF.Sin(phase * 2f + theta * wavesPerRing + tBand * 6.28f) * amp;
					Vector2 point = center + theta.ToRotationVector2() * rho;
					Vector2 diff = point - prev;
					float len = diff.Length();
					if (len > 0.01f)
						Main.spriteBatch.Draw(mp, prev - Main.screenPosition, null, waveColor,
							diff.ToRotation(), Vector2.Zero, new Vector2(len, 1.5f), SpriteEffects.None, 0);
					prev = point;
				}
			}
		}

		/// <summary>Phantom 系荧光配方：一条锐利同色芯线（3a 环缘柔晕已删）；
		/// 双盘径向渐变底色由 PostDrawTiles 每佩戴者铺两层（外盘/内盘，本函数不再负责）。
		/// 站着静止；大小只随 MoveFactor。</summary>
		private static void DrawTrailRing(Vector2 center, float radiusPx, Color baseColor, Effect eff, Texture2D noise)
		{
			var worldPoints = BuildRingPoints(center, radiusPx);

			// 锐利芯线：同色饱和，不掺白；横截面 band³ 让线自己羽化
			var core = new LuxPrimitiveTrail(_ => 4.5f, _ => baseColor * 0.9f, eff, 26, false);
			core.Draw(worldPoints, -Main.screenPosition, noise, 0f, true);
		}

		/// <summary>
		/// 誓约闪避成功后的绿焰余辉（走 <see cref="PostDrawTiles"/> 这条已验证可见的批次：Additive + GameViewMatrix）：
		/// <see cref="VowrosePlayer.OathDodgeFlashTime"/> 存续期间在玩家身上叠一团呼吸柔晕 + 一圈外扩细环，
		/// 与 <see cref="VowrosePlayer.EmitOathDodgeFlames"/> 的绿焰爆散同色（召唤系碧绿）。
		/// 冲刺（誓约魂穿）已废用，原蓄势/冲击波绘制随之删除。
		/// </summary>
		private static void DrawOathDodgeGlow()
		{
			Texture2D mp = ProceduralNoises.PixelationNoise;
			Texture2D bloom = ProceduralNoises.SoftBloomCircle;
			if ((mp is null || mp.IsDisposed) && (bloom is null || bloom.IsDisposed))
				return;

			VowroseAuraPalette.GetColors(VowroseClass.Summon, out _, out Color soul);
			float time = Main.GlobalTimeWrappedHourly;

			foreach (Player player in Main.ActivePlayers)
			{
				if (player.dead || !VowroseAuraRules.IsWearing(player))
					continue;

				var vp = player.GetModPlayer<VowrosePlayer>();
				if (vp.OathDodgeFlashTime <= 0)
					continue;

				// 0→1：余辉由亮转灭（首帧最亮，末帧收干净，不硬切）
				float life = 1f - vp.OathDodgeFlashTime / (float)VowrosePlayer.OathDodgeFlashFrames;
				float fade = 1f - life;
				float breathe = 0.85f + 0.15f * MathF.Sin(time * 34f);
				Vector2 center = player.Center - Main.screenPosition;
				if (center.X < -200f || center.X > Main.screenWidth + 200f ||
					center.Y < -200f || center.Y > Main.screenHeight + 200f)
					continue;

				// 中心柔晕：贴身一团，随余辉衰减
				if (bloom is not null && !bloom.IsDisposed)
				{
					float radius = MathHelper.Lerp(56f, 132f, life) * breathe;
					Main.spriteBatch.Draw(bloom, center, null, TintForAdditive(soul, 0.42f * fade), 0f,
						bloom.Size() * 0.5f, radius / bloom.Width, SpriteEffects.None, 0f);
				}

				// 外扩细环：从体块边缘舔出去，越扩散越细越淡（与绿焰火舌同向）
				if (mp is not null && !mp.IsDisposed)
				{
					float ringR = MathHelper.Lerp(34f, 118f, life);
					DrawSegmentCircle(mp, center, ringR, TintForAdditive(soul, 0.70f * fade), 64,
						MathHelper.Lerp(4.5f, 1.2f, life));
					DrawSegmentCircle(mp, center, ringR * 0.62f,
						TintForAdditive(Color.Lerp(soul, Color.White, 0.40f), 0.45f * fade), 48,
						MathHelper.Lerp(3f, 1f, life));
				}
			}
		}

		/// <summary>
		/// 检视 · 内圈音乐可视化（2026-12-28：96 根径向柱升级为<b>填充向量曲线</b> + LuxSR 客制化增强）。
		/// 曲线底部严格贴在内圈线（<see cref="VowrosePlayer.InnerRadiusPx"/>）上、只向外填充，不填内圈内部；
		/// 96 段真频谱/伪频谱经轻量圆周平滑 + 环形斜率限幅后用周期 Catmull-Rom 插值成 288 个采样点，外缘叠亮轮廓线。
		/// 可选的真节拍 flux 脉冲、高频火花、分频染色、极坐标波形裙摆、曲目进度弧与
		/// 外圈联动读取 LuxSR 客制化配置（<see cref="VowroseVisualizerConfig"/>），未装 LuxSR 时默认全开。
		/// <para>
		/// <b>音乐来源与频谱</b>：
		/// <list type="bullet">
		/// <item><b>玩家自己导入的曲子</b>（<c>U</c> 键播放，见 <see cref="VowroseMusicPlayer"/>）——解码时顺手做 FFT，
		/// 这里直接读 <see cref="VowroseMusicPlayer.SpectrumBands"/> / <see cref="VowroseMusicPlayer.SpectrumPeaks"/>，
		/// 是<b>真波谱</b>（鼓点、贝斯、人声、镲片各不相同）；节拍用真谱通量包络 <see cref="VowroseMusicPlayer.BeatPulse"/>；</item>
		/// <item><b>环境音乐</b>（<see cref="GetMusicAudible"/>）——FNA 流式播放不暴露 PCM，只能退回
		/// 「曲目种子 + 三层整数波正弦 + 底鼓/镲片脉冲」的伪造频谱（<see cref="SpectrumSample"/>），节拍也走时间伪节拍。</item>
		/// </list>
		/// </para>
		/// <para>填充三角形走裸设备 BasicEffect + DrawUserIndexedPrimitives，前后成对 End/Begin 保持外层 SpriteBatch 可正常收尾。</para>
		/// <para>饰品设为不可见（<see cref="VowrosePlayer.VanityHidden"/>）时可视化随光环一起隐藏；音乐播放不受影响。</para>
		/// </summary>
		private const int VisualizerBars = 96;
		private const int CurveSamples = 288;

		private static readonly float[] _vizBandAmps = new float[VisualizerBars];
		private static readonly float[] _vizBandPeaks = new float[VisualizerBars];
		private static readonly float[] _vizCurveAmps = new float[VisualizerBars];
		private static readonly float[] _vizCurveTemp = new float[VisualizerBars];
		private static readonly float[] _curveOuterRadius = new float[CurveSamples];
		private static readonly float[] _curveAmpAt = new float[CurveSamples];
		private static readonly Color[] _curveColors = new Color[CurveSamples];
		private static readonly VertexPositionColor[] _curveVertices = new VertexPositionColor[CurveSamples * 4];
		private static readonly short[] _curveIndices = BuildCurveIndices();
		private static BasicEffect _curveEffect;
		private static GraphicsDevice _curveEffectDevice;

		public override void Unload()
		{
			// mod 卸载/重载可能发生在 .NET 工作线程，直接 Dispose 图形资源会触发
			// "most FNA3D audio/graphics functions must be called on the main thread"；
			// 队列到主线程再释放（与 VowroseMusicPlayer.Unload 同惯例）。
			BasicEffect effect = _curveEffect;
			_curveEffect = null;
			_curveEffectDevice = null;
			if (effect is not null && !Main.dedServ)
				Main.QueueMainThreadAction(effect.Dispose);
		}

		private static short[] BuildCurveIndices()
		{
			var indices = new short[CurveSamples * 12];
			int k = 0;

			for (int i = 0; i < CurveSamples; i++)
			{
				int j = (i + 1) % CurveSamples;
				short inI = (short)(i * 2);
				short outI = (short)(i * 2 + 1);
				short inJ = (short)(j * 2);
				short outJ = (short)(j * 2 + 1);
				indices[k++] = inI;
				indices[k++] = outI;
				indices[k++] = outJ;
				indices[k++] = inI;
				indices[k++] = outJ;
				indices[k++] = inJ;
			}

			int skirtBase = CurveSamples * 2;
			for (int i = 0; i < CurveSamples; i++)
			{
				int j = (i + 1) % CurveSamples;
				short inI = (short)(skirtBase + i * 2);
				short outI = (short)(skirtBase + i * 2 + 1);
				short inJ = (short)(skirtBase + j * 2);
				short outJ = (short)(skirtBase + j * 2 + 1);
				indices[k++] = inI;
				indices[k++] = outI;
				indices[k++] = outJ;
				indices[k++] = inI;
				indices[k++] = outJ;
				indices[k++] = inJ;
			}

			return indices;
		}

		private static void DrawInspectEqualizer()
		{
			Texture2D mp = ProceduralNoises.PixelationNoise;
			if (mp is null || mp.IsDisposed)
				return;

			Texture2D bloom = ProceduralNoises.SoftBloomCircle;
			if (bloom is not null && bloom.IsDisposed)
				bloom = null;

			// 音乐来源：U 键播放的本地音乐优先，否则回到环境音乐
			bool ownMusic = VowroseMusicPlayer.IsPlaying;
			float level = ownMusic ? VowroseMusicPlayer.Level : GetMusicAudible();
			if (level <= 0.01f)
				return;   // 音乐关了 / 当前没有曲目 → 不显示可视化

			float time = Main.GlobalTimeWrappedHourly;
			int track = ownMusic ? VowroseMusicPlayer.VisualizerSeed : Main.curMusic;

			// 用户音乐 = 真波谱；环境音乐没有 PCM 可用，走伪造频谱兜底
			float[] realBands = ownMusic ? VowroseMusicPlayer.SpectrumBands : null;
			float[] realPeaks = ownMusic ? VowroseMusicPlayer.SpectrumPeaks : null;
			bool hasRealSpectrum = realBands is { Length: > 0 };

			PrepareVisualizerBands(realBands, realPeaks, hasRealSpectrum, time, track);

			float beat = hasRealSpectrum ? VowroseMusicPlayer.BeatPulse : FakeBeatPulse(time, track);
			float highEnergy = GetHighEnergy(hasRealSpectrum, realBands, time, track);
			VowroseVisualizerOptions options = VowroseVisualizerConfig.Read();

			foreach (Player player in Main.ActivePlayers)
			{
				if (player.dead || !VowroseAuraRules.IsWearing(player))
					continue;

				var vp = player.GetModPlayer<VowrosePlayer>();
				if (vp.VanityHidden)
					continue;   // 饰品设为不可见 → 可视化随光环一起隐藏；音乐继续播放
				float fade = vp.InspectFade;                       // 检视淡入淡出
				if (fade * level <= 0.01f)
					continue;

				Vector2 center = player.Center - Main.screenPosition;
				float ringR = vp.InnerRadiusPx;
				float cull = ringR * 1.9f + 180f;
				if (center.X < -cull || center.X > Main.screenWidth + cull ||
					center.Y < -cull || center.Y > Main.screenHeight + cull)
					continue;

				VowroseAuraPalette.GetColors(VowroseAuraRules.GetClass(player), out Color outerColor, out Color innerColor);

				float maxLen = MathHelper.Clamp(ringR * 0.30f, 26f, 150f);
				float spin = time * 0.16f;   // 整圈极慢自转，避免"死图"

				if (options.FilledCurve)
				{
					BuildInspectCurve(center, ringR, maxLen, spin, fade, level,
						options.BeatPulse ? beat : 0f, innerColor, outerColor, options.BandTint, options.WaveSkirt, time);

					int vertexCount = options.WaveSkirt ? CurveSamples * 4 : CurveSamples * 2;
					int triangleCount = options.WaveSkirt ? CurveSamples * 4 : CurveSamples * 2;
					DrawFilledCurvePrimitive(vertexCount, triangleCount);
					DrawCurveOutline(mp, center, spin, ringR, fade, level);

					if (options.HighSparks)
						DrawHighSparks(bloom, center, spin, maxLen, fade, level, highEnergy, time, track);
				}
				else
				{
					DrawClassicBars(mp, center, ringR, maxLen, spin, fade, level, innerColor, outerColor, options.BandTint);
				}

				if (options.BeatPulse)
					DrawBeatRipple(mp, center, ringR, maxLen, fade, level, beat, innerColor);

				if (options.TrackProgress && ownMusic)
					DrawTrackProgressArc(mp, bloom, center, ringR, maxLen, fade, level, innerColor);
			}
		}

		private static void PrepareVisualizerBands(float[] realBands, float[] realPeaks, bool hasRealSpectrum,
			float time, int track)
		{
			for (int i = 0; i < VisualizerBars; i++)
			{
				float freq = i / (float)VisualizerBars;
				float amp;
				float peak;

				if (hasRealSpectrum && i < realBands.Length)
				{
					amp = realBands[i];
					peak = realPeaks is not null && i < realPeaks.Length ? realPeaks[i] : amp;
				}
				else
				{
					amp = SpectrumSample(freq, time, track);
					peak = MathF.Max(amp, SpectrumSample(freq, time - 0.26f, track) * 1.04f);
				}

				_vizBandAmps[i] = MathHelper.Clamp(amp, 0f, 1f);
				_vizBandPeaks[i] = MathHelper.Clamp(peak, 0f, 1f);
			}

			SmoothCurveBands();
		}

		/// <summary>
		/// 填充曲线专用频段整形（参照圆形音乐可视化通行做法：保留逐频段峰谷，只抑制单频段“垂直悬崖”）：
		/// ① 一遍轻量圆周 3 点平滑 [1,2,1]/4，只削单频段毛刺；
		/// ② 环形双向幅度斜率限幅：相邻频段差 ≤ <see cref="CurveBandMaxStep"/>（约 43px），
		///    孤峰断崖被摊成约 1 个频段宽的陡坡，而多频段组成的峰群轮廓基本原样保留。
		/// 经典柱状均衡器仍用原始 <see cref="_vizBandAmps"/>。
		/// </summary>
		private const float CurveBandMaxStep = 0.36f;

		private static void SmoothCurveBands()
		{
			for (int i = 0; i < VisualizerBars; i++)
			{
				_vizCurveTemp[i] = _vizBandAmps[WrapBand(i - 1)] * 0.25f
					+ _vizBandAmps[i] * 0.5f
					+ _vizBandAmps[WrapBand(i + 1)] * 0.25f;
			}

			Array.Copy(_vizCurveTemp, _vizCurveAmps, VisualizerBars);

			for (int i = 0; i < VisualizerBars; i++)
			{
				float prev = _vizCurveAmps[WrapBand(i - 1)];
				_vizCurveAmps[i] = MathHelper.Clamp(_vizCurveAmps[i], prev - CurveBandMaxStep, prev + CurveBandMaxStep);
			}

			for (int i = VisualizerBars - 1; i >= 0; i--)
			{
				float next = _vizCurveAmps[WrapBand(i + 1)];
				_vizCurveAmps[i] = MathHelper.Clamp(_vizCurveAmps[i], next - CurveBandMaxStep, next + CurveBandMaxStep);
			}
		}

		private static float SampleBandCurve(int sampleIndex)
		{
			float ft = sampleIndex / (float)CurveSamples * VisualizerBars;
			int b = (int)MathF.Floor(ft);
			float t = ft - b;

			float p0 = _vizCurveAmps[WrapBand(b - 1)];
			float p1 = _vizCurveAmps[WrapBand(b)];
			float p2 = _vizCurveAmps[WrapBand(b + 1)];
			float p3 = _vizCurveAmps[WrapBand(b + 2)];

			float t2 = t * t;
			float t3 = t2 * t;
			float value = 0.5f * ((2f * p1) + (-p0 + p2) * t
				+ (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2
				+ (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
			return MathHelper.Clamp(value, 0f, 1.05f);
		}

		private static int WrapBand(int index)
		{
			index %= VisualizerBars;
			return index < 0 ? index + VisualizerBars : index;
		}

		private static void BuildInspectCurve(Vector2 center, float ringR, float maxLen, float spin,
			float fade, float level, float beatBoost, Color innerColor, Color outerColor,
			bool bandTint, bool waveSkirt, float time)
		{
			float beatScale = 1f + 0.14f * beatBoost;

			// Catmull-Rom 插值（3 采样点/频段）直接决定外轮廓，保留频段锯齿起伏、不做半径二次抹平
			for (int s = 0; s < CurveSamples; s++)
			{
				float amp = SampleBandCurve(s);
				_curveAmpAt[s] = MathHelper.Clamp(amp, 0f, 1f);
				_curveOuterRadius[s] = ringR + (5f + maxLen * amp) * level * beatScale;
			}

			int skirtBase = CurveSamples * 2;
			for (int s = 0; s < CurveSamples; s++)
			{
				float amp01 = _curveAmpAt[s];
				float freq = s / (float)CurveSamples;
				Color bandColor = bandTint ? Color.Lerp(innerColor, outerColor, freq * 0.85f) : innerColor;

				float ang = spin + MathHelper.TwoPi * s / CurveSamples;
				Vector2 dir = ang.ToRotationVector2();
				float outerR = _curveOuterRadius[s];

				_curveColors[s] = bandColor;

				float alphaInner = MathHelper.Clamp((0.05f + 0.14f * amp01) * fade * level, 0f, 1f);
				float alphaOuter = MathHelper.Clamp((0.20f + 0.55f * amp01) * fade * level, 0f, 1f);
				Color innerCol = new(bandColor.R, bandColor.G, bandColor.B, (byte)(alphaInner * 255f));
				Color outerBase = Color.Lerp(bandColor, Color.White, 0.18f + 0.45f * amp01);
				Color outerCol = new(outerBase.R, outerBase.G, outerBase.B, (byte)(alphaOuter * 255f));

				_curveVertices[s * 2] = new VertexPositionColor(new Vector3(center + dir * ringR, 0f), innerCol);
				_curveVertices[s * 2 + 1] = new VertexPositionColor(new Vector3(center + dir * outerR, 0f), outerCol);

				if (waveSkirt)
				{
					// 5 瓣极坐标行波（整数波闭合无缝），外侧半透明裙摆拖尾
					float wave = 0.5f + 0.5f * MathF.Sin(ang * 5f - time * 2.4f);
					float skirtLen = (ringR * 0.065f + maxLen * (0.07f + 0.12f * amp01))
						* level * (0.30f + 0.70f * wave);
					float skirtOuterR = outerR + skirtLen;
					float skirtAlpha = MathHelper.Clamp((0.035f + 0.075f * amp01) * fade * level, 0f, 1f);
					Color skirtInner = new(bandColor.R, bandColor.G, bandColor.B, (byte)(skirtAlpha * 255f));
					Color skirtOuter = new(bandColor.R, bandColor.G, bandColor.B, (byte)0);

					_curveVertices[skirtBase + s * 2] =
						new VertexPositionColor(new Vector3(center + dir * outerR, 0f), skirtInner);
					_curveVertices[skirtBase + s * 2 + 1] =
						new VertexPositionColor(new Vector3(center + dir * skirtOuterR, 0f), skirtOuter);
				}
			}
		}

		private static void DrawFilledCurvePrimitive(int vertexCount, int triangleCount)
		{
			if (vertexCount <= 0 || triangleCount <= 0)
				return;

			GraphicsDevice device = Main.instance.GraphicsDevice;
			if (_curveEffect is null || _curveEffect.IsDisposed || !ReferenceEquals(_curveEffectDevice, device))
			{
				_curveEffect?.Dispose();
				_curveEffect = new BasicEffect(device)
				{
					VertexColorEnabled = true,
					TextureEnabled = false,
					LightingEnabled = false
				};
				_curveEffectDevice = device;
			}

			SpriteBatch sb = Main.spriteBatch;
			sb.End();
			try
			{
				using var state = new VfxDeviceState(device, targets: false);
				device.RasterizerState = RasterizerState.CullNone;
				device.BlendState = BlendState.Additive;
				device.DepthStencilState = DepthStencilState.None;

				Matrix view = Main.GameViewMatrix.TransformationMatrix;
				Matrix projection = Matrix.CreateOrthographicOffCenter(
					0f, device.Viewport.Width, device.Viewport.Height, 0f, 0f, 1f);
				_curveEffect.World = Matrix.Identity;
				_curveEffect.View = view;
				_curveEffect.Projection = projection;
				_curveEffect.CurrentTechnique.Passes[0].Apply();

				device.DrawUserIndexedPrimitives(PrimitiveType.TriangleList,
					_curveVertices, 0, vertexCount, _curveIndices, 0, triangleCount);
				Main.pixelShader.CurrentTechnique.Passes[0].Apply();
			}
			finally
			{
				sb.Begin(SpriteSortMode.Immediate, BlendState.Additive, SamplerState.LinearWrap,
					DepthStencilState.None, RasterizerState.CullNone, null, Main.GameViewMatrix.TransformationMatrix);
			}
		}

		private static void DrawCurveOutline(Texture2D mp, Vector2 center, float spin, float ringR,
			float fade, float level)
		{
			float thickness = MathHelper.Clamp(ringR * 0.0075f, 1.8f, 3.4f);
			for (int i = 0; i < CurveSamples; i++)
			{
				int j = (i + 1) % CurveSamples;
				float a0 = spin + MathHelper.TwoPi * i / CurveSamples;
				float a1 = spin + MathHelper.TwoPi * j / CurveSamples;
				Vector2 p0 = center + a0.ToRotationVector2() * _curveOuterRadius[i];
				Vector2 p1 = center + a1.ToRotationVector2() * _curveOuterRadius[j];
				Vector2 diff = p1 - p0;
				float len = diff.Length();
				if (len <= 0.01f)
					continue;

				float amp = MathHelper.Clamp((_curveAmpAt[i] + _curveAmpAt[j]) * 0.5f, 0f, 1f);
				Color band = _curveColors[i];
				Color color = TintForAdditive(Color.Lerp(band, Color.White, 0.35f + 0.40f * amp),
					MathHelper.Clamp((0.28f + 0.50f * amp) * fade * level, 0f, 1f));
				Main.spriteBatch.Draw(mp, p0, null, color, diff.ToRotation(), Vector2.Zero,
					new Vector2(len * 1.08f, thickness), SpriteEffects.None, 0f);
			}
		}

		private static void DrawClassicBars(Texture2D mp, Vector2 center, float ringR, float maxLen,
			float spin, float fade, float level, Color innerColor, Color outerColor, bool bandTint)
		{
			float barW = MathHelper.Clamp(ringR * 0.0085f, 2.2f, 6f);
			for (int i = 0; i < VisualizerBars; i++)
			{
				float freq = i / (float)VisualizerBars;
				float amp = _vizBandAmps[i];
				float peak = _vizBandPeaks[i];
				Color bandColor = bandTint ? Color.Lerp(innerColor, outerColor, freq * 0.85f) : innerColor;

				float ang = spin + MathHelper.TwoPi * i / VisualizerBars;
				Vector2 dir = ang.ToRotationVector2();
				Vector2 at = center + dir * (ringR - barW * 0.5f);

				// 外侧主柱：柱高 + 亮度都随「音乐音量」变化
				float outerLen = (6f + maxLen * amp) * level;
				Color barColor = TintForAdditive(Color.Lerp(bandColor, Color.White, amp * amp * 0.8f),
					(0.18f + 0.62f * amp) * fade * level);
				Main.spriteBatch.Draw(mp, at, null, barColor, ang, Vector2.Zero,
					new Vector2(outerLen, barW), SpriteEffects.None, 0f);

				// 内侧镜像短柱
				float innerLen = (4f + maxLen * amp * 0.42f) * level;
				Color echoColor = TintForAdditive(bandColor, (0.10f + 0.26f * amp) * fade * level);
				Main.spriteBatch.Draw(mp, at, null, echoColor, ang + MathHelper.Pi, Vector2.Zero,
					new Vector2(innerLen, barW * 0.9f), SpriteEffects.None, 0f);

				// 峰值帽
				Vector2 capPos = center + dir * (ringR + (6f + maxLen * peak) * level);
				float capSize = barW * 1.8f;
				Color capColor = TintForAdditive(Color.Lerp(bandColor, Color.White, 0.72f),
					(0.40f + 0.45f * peak) * fade * level);
				Main.spriteBatch.Draw(mp, capPos, null, capColor, ang, new Vector2(0.5f),
					new Vector2(capSize), SpriteEffects.None, 0f);
			}
		}

		private static void DrawHighSparks(Texture2D bloom, Vector2 center, float spin, float maxLen,
			float fade, float level, float highEnergy, float time, int track)
		{
			if (bloom is null || highEnergy <= 0.08f)
				return;

			int count = 4 + (int)(highEnergy * 9f);
			for (int s = 0; s < count; s++)
			{
				float life = (time * (0.85f + 0.11f * (s % 3)) + s * 0.6180339f + track * 0.137f) % 1f;
				if (life < 0f)
					life += 1f;

				float ang = spin + s * 2.3999632f + MathF.Sin(time * 0.8f + s * 1.7f) * 0.22f;
				float rel = (ang - spin) / MathHelper.TwoPi;
				rel -= MathF.Floor(rel);
				int idx = (int)(rel * CurveSamples) % CurveSamples;

				float baseR = _curveOuterRadius[idx];
				float drift = life * (8f + maxLen * 0.42f) * level;
				Vector2 pos = center + ang.ToRotationVector2() * (baseR + drift);

				float flicker = 0.55f + 0.45f * MathF.Sin(time * 12f + s * 2.1f);
				float alpha = highEnergy * (1f - life) * flicker * fade * level * 0.9f;
				if (alpha <= 0.02f)
					continue;

				float size = MathHelper.Lerp(8f, 2.5f, life) * (0.75f + 0.12f * (s % 4));
				Color sparkColor = TintForAdditive(Color.Lerp(_curveColors[idx], Color.White, 0.62f), alpha);
				Main.spriteBatch.Draw(bloom, pos, null, sparkColor, 0f, bloom.Size() * 0.5f,
					size / bloom.Width, SpriteEffects.None, 0f);
			}
		}

		private static void DrawBeatRipple(Texture2D mp, Vector2 center, float ringR, float maxLen,
			float fade, float level, float beat, Color innerColor)
		{
			if (beat <= 0.03f)
				return;

			float radius = ringR + (maxLen * 0.86f + 12f) * level + (1f - beat) * ringR * 0.18f;
			float alpha = MathHelper.Clamp(beat * beat * 0.38f * fade * level, 0f, 1f);
			DrawSegmentCircle(mp, center, radius,
				TintForAdditive(Color.Lerp(innerColor, Color.White, 0.28f), alpha), 96, 2.2f);

			float radius2 = ringR + (maxLen * 0.62f + 8f) * level + (1f - beat) * ringR * 0.11f;
			float alpha2 = MathHelper.Clamp(beat * 0.22f * fade * level, 0f, 1f);
			DrawSegmentCircle(mp, center, radius2, TintForAdditive(innerColor, alpha2), 80, 1.6f);
		}

		private static void DrawTrackProgressArc(Texture2D mp, Texture2D bloom, Vector2 center,
			float ringR, float maxLen, float fade, float level, Color innerColor)
		{
			float progress = MathHelper.Clamp(VowroseMusicPlayer.TrackProgress, 0f, 1f);
			float radius = ringR + (maxLen * 0.94f + 14f) * level;
			if (radius <= 1f)
				return;

			float thickness = MathHelper.Clamp(ringR * 0.007f, 1.8f, 3.2f);
			const float Start = -MathHelper.PiOver2;

			DrawArc(mp, center, radius, Start, MathHelper.TwoPi,
				TintForAdditive(innerColor, 0.16f * fade * level), thickness * 0.85f, 96);

			if (progress <= 0.001f)
				return;

			float sweep = MathHelper.TwoPi * progress;
			Color progressColor = TintForAdditive(Color.Lerp(innerColor, Color.White, 0.55f),
				MathHelper.Clamp(0.62f * fade * level, 0f, 1f));
			DrawArc(mp, center, radius, Start, sweep, progressColor, thickness * 1.15f, 96);

			if (bloom is not null)
			{
				Vector2 tip = center + (Start + sweep).ToRotationVector2() * radius;
				float dotSize = thickness * 4.2f;
				Main.spriteBatch.Draw(bloom, tip, null,
					TintForAdditive(Color.Lerp(innerColor, Color.White, 0.75f),
						MathHelper.Clamp(0.45f * fade * level, 0f, 1f)),
					0f, bloom.Size() * 0.5f, dotSize / bloom.Width, SpriteEffects.None, 0f);
			}
		}

		private static void DrawArc(Texture2D mp, Vector2 center, float radius, float startAngle,
			float sweep, Color color, float thickness, int segments)
		{
			if (mp is null || sweep <= 0.0001f || radius <= 0.01f)
				return;

			int steps = Math.Max(2, (int)MathF.Ceiling(segments * MathF.Max(0.08f, MathF.Abs(sweep) / MathHelper.TwoPi)));
			Vector2 prev = center + startAngle.ToRotationVector2() * radius;
			for (int s = 1; s <= steps; s++)
			{
				float ang = startAngle + sweep * (s / (float)steps);
				Vector2 point = center + ang.ToRotationVector2() * radius;
				Vector2 diff = point - prev;
				float len = diff.Length();
				if (len > 0.01f)
				{
					Main.spriteBatch.Draw(mp, prev, null, color, diff.ToRotation(), Vector2.Zero,
						new Vector2(len * 1.06f, thickness), SpriteEffects.None, 0f);
				}
				prev = point;
			}
		}

		private static float GetHighEnergy(bool hasRealSpectrum, float[] realBands, float time, int track)
		{
			if (hasRealSpectrum && realBands is { Length: > 0 })
			{
				int n = Math.Min(18, realBands.Length);
				int start = realBands.Length - n;
				float sum = 0f;
				for (int b = start; b < realBands.Length; b++)
					sum += realBands[b];
				return MathHelper.Clamp(sum / n * 2.1f, 0f, 1f);
			}

			float sumFake = 0f;
			for (int i = 0; i < 6; i++)
				sumFake += SpectrumSample(0.82f + 0.03f * i, time, track);
			return MathHelper.Clamp(sumFake / 6f * 1.55f, 0f, 1f);
		}

		private static float FakeBeatPulse(float time, int track)
		{
			float phase = (time * 1.9f + track * 0.173f) % 1f;
			if (phase < 0f)
				phase += 1f;
			float p = 1f - phase;
			return p * p * p;
		}

		/// <summary>
		/// 当前环境音乐的<b>可听强度</b>（0~1）。原版 <c>Main.UpdateAudio</c> 实证：
		/// <list type="bullet">
		/// <item>玩家把音乐音量拉到 0 ⇒ <c>Main.musicVolume == 0</c>，且 <c>newMusic</c> 被强制置 <c>0</c>（0 号 = 静音轨）；</item>
		/// <item>实际音量 = <c>musicFade[curMusic] * musicVolume</c>（原版混音就是这两者相乘）。</item>
		/// </list>
		/// 所以这里同时要求「曲目 &gt; 0」与「两者乘积 &gt; 0」，关音乐 / 没曲目都返回 0。
		/// </summary>
		private static float GetMusicAudible()
		{
			if (Main.dedServ)
				return 0f;

			int track = Main.curMusic;
			if (track <= 0 || track >= Main.musicFade.Length)
				return 0f;

			return MathHelper.Clamp(Main.musicFade[track] * Main.musicVolume, 0f, 1f);
		}

		/// <summary>
		/// 伪频谱采样（0~1）：<paramref name="freq"/> 0 = 低频、1 = 高频。
		/// 三层整数波正弦（2/5/11 圈，保证首尾相接无缝）+ 低频铺底 + 底鼓脉冲 + 高频镲片刺；
		/// <paramref name="track"/> 做相位种子，所以换一首环境音乐整圈花样也跟着换。
		/// </summary>
		private static float SpectrumSample(float freq, float t, int track)
		{
			float seed = track * 0.6180339f % 1f * 8f;   // 黄金比例散开各曲子的相位

			float slow = MathF.Sin(freq * 12.566f + t * 1.6f + seed);          // 2 圈
			float mid = MathF.Sin(freq * 31.416f - t * 2.7f + seed * 1.7f);    // 5 圈
			float fast = MathF.Sin(freq * 69.115f + t * 5.1f + seed * 2.3f);   // 11 圈

			float v = 0.5f + 0.34f * slow + 0.20f * mid + 0.12f * fast;
			v = MathHelper.Clamp(v, 0f, 1f);

			// 低频侧铺底更厚（真实频谱的典型形状）
			float bass = MathF.Exp(-freq * 2.6f);
			v *= 0.58f + 0.42f * bass;

			// 底鼓：低频整片弹起，峰值高、衰减快
			float kick = MathF.Pow(MathF.Max(0f, MathF.Sin(t * 5.8f + seed)), 10f);
			v += kick * bass * 0.55f;

			// 镲片：高频侧快速闪烁的细刺
			float hat = MathF.Pow(MathF.Max(0f, MathF.Sin(freq * 119.38f + t * 7.7f + seed)), 22f);   // 19 圈
			v += hat * freq * 0.40f;

			return MathHelper.Clamp(v, 0f, 1f);
		}

		/// <summary>直通 alpha 纹理专用调色：亮度乘进 RGB、alpha 固定 255（SrcAlpha=1 → 贡献 = tint × tex.a，线性无平方惩罚）。</summary>
		internal static Color TintForAdditive(Color baseColor, float brightness)
		{
			return new Color((int)(baseColor.R * brightness), (int)(baseColor.G * brightness), (int)(baseColor.B * brightness), 255);
		}

		/// <summary>64 段闭合成环的角度采样点（屏幕坐标 +Y 向下，正角向下）。复用静态缓冲，避免每帧分配。</summary>
		private static readonly Vector2[] RingBuffer = new Vector2[65];

		private static Vector2[] BuildRingPoints(Vector2 center, float radius)
		{
			const int Segs = 64;
			for (int i = 0; i < Segs; i++)
			{
				float a = i / (float)Segs * MathHelper.TwoPi;
				RingBuffer[i] = center + a.ToRotationVector2() * radius;
			}
			RingBuffer[Segs] = RingBuffer[0];
			return RingBuffer;
		}
	}
}
