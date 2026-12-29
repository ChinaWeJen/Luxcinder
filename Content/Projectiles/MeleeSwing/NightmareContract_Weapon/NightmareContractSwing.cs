using System;
using System.Collections.Generic;
using Luxcinder.Assets.Register;
using Luxcinder.Common.Graphics;
using Luxcinder.Content.Items.BOSS_Booty.NightmareCore;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Projectiles.MeleeSwing.NightmareContract_Weapon
{
	/// <summary>
	/// 噩梦契约的自定义挥砍（2026-12-12，DxP）：
	/// 平时一段横劈；双刀解锁后（侵蚀 ≥ 50）横劈结束立刻从终点反向由下往上撩一记。
	/// 手位、挥砍角、刀身绘制与 0.5 秒残影共用 <see cref="NightmareSlashMotion"/>。
	/// </summary>
	public sealed class NightmareContractSwing : ModProjectile
	{
		public override string Texture => LuxTexture.InvisAsset.Path;

		// 贴图里握把的像素位置（58×62）。
		private const float HiltX = 7f;
		private const float HiltY = 56f;
		// 贴图中心原点 (29,31)，刀尖相对中心的像素位置 (25,-29) → 刀尖像素 (54,2)
		private const float BladeCenterX = 29f;
		private const float BladeCenterY = 31f;
		private const float BladeTipOffsetX = 25f;
		private const float BladeTipOffsetY = -29f;
		private const float RotationOffsetRight = -NightmareSlashMotion.BladeAxisRight;
		private const float RotationOffsetLeft = -NightmareSlashMotion.BladeAxisLeft;

		private const int FlagSound = 1 << 0;
		private const int FlagSecondImmunity = 1 << 1;
		private const int FlagWave = 1 << 2;
		private const int FlagClearTrail = 1 << 3;
		private const int FlagClearSecondTrail = 1 << 4;

		// 拖尾点（不依赖 Projectile.oldPos：held projectile 的 oldPos 可能不更新）
		// 存的是相对玩家锚点的局部坐标：玩家移动只整体平移，不改变拖尾几何形状
		private const int TrailPointCount = 14;
		private readonly Vector2[] _trailPoints = new Vector2[TrailPointCount];
		private readonly float[] _trailScales = new float[TrailPointCount];
		private int _trailHead = -1;
		private int _trailCount;
		private readonly List<Vector2> _smoothPoints = new();
		private readonly List<Vector2> _evenPoints = new();
		private readonly List<float> _rawScales = new();
		private readonly List<float> _evenScales = new();
		// 拖尾落点对齐底晕刀尖（放大绘制的底辉残影），而不是本体刀尖（相对玩家锚点）
		private Vector2 _trailTipLocal;

		private Player Owner => Main.player[Projectile.owner];

		public override void SetStaticDefaults()
		{
			ProjectileID.Sets.HeldProjDoesNotUsePlayerGfxOffY[Type] = true;

			ModLoader.GetMod("Luxcinder")?.Logger.Info("[NightmareContractSwing] build 2026-12-13a loaded");
		}

		public override void SetDefaults()
		{
			Projectile.width = 4;
			Projectile.height = 4;
			Projectile.aiStyle = -1;

			Projectile.friendly = true;
			Projectile.hostile = false;
			Projectile.penetrate = -1;
			Projectile.tileCollide = false;
			Projectile.ignoreWater = true;
			Projectile.ownerHitCheck = true;
			Projectile.DamageType = DamageClass.Melee;

			Projectile.usesLocalNPCImmunity = true;
			Projectile.localNPCHitCooldown = 9999;

			Projectile.timeLeft = 3600;
		}

		public override void OnSpawn(IEntitySource source)
		{
			Projectile.spriteDirection = Main.MouseWorld.X >= Owner.MountedCenter.X ? 1 : -1;

			int duration = (int)MathF.Abs(Projectile.ai[1]);
			if (duration <= 0)
				duration = 30;

			Projectile.localNPCHitCooldown = duration + 2;

			// 双刀解锁（侵蚀 ≥ 50）即两段：横劈接竖劈；狂暴同理。
			Projectile.localAI[2] = IsTwoPhaseState(Owner) ? 1f : 0f;
			LogStateOnce();
		}

		private static bool IsTwoPhaseState(Player player)
		{
			var mp = player.GetModPlayer<NightmareContractPlayer>();
			return mp.IsRaging || mp.ErosionValue >= 50f;
		}

		private static int _lastLoggedTwoPhase = -1;

		private void LogStateOnce()
		{
			int state = Projectile.localAI[2] > 0.5f ? 1 : 0;
			if (_lastLoggedTwoPhase == state)
				return;

			_lastLoggedTwoPhase = state;
			var mp = Owner.GetModPlayer<NightmareContractPlayer>();
			ModLoader.GetMod("Luxcinder")?.Logger.Info(
				$"[NightmareContractSwing] twoPhase={state} raging={mp.IsRaging} erosion={(int)mp.ErosionValue}");
		}

		private int Duration
		{
			get
			{
				int duration = (int)MathF.Abs(Projectile.ai[1]);
				return duration <= 0 ? 30 : duration;
			}
		}

		private bool TwoPhase => Projectile.localAI[2] > 0.5f;

		public override void SendExtraAI(System.IO.BinaryWriter writer)
		{
			writer.Write((sbyte)Projectile.spriteDirection);
			writer.Write(Projectile.localAI[2]);
		}

		public override void ReceiveExtraAI(System.IO.BinaryReader reader)
		{
			Projectile.spriteDirection = reader.ReadSByte();
			Projectile.localAI[2] = reader.ReadSingle();
		}

		public override void AI()
		{
			Player player = Owner;
			if (!player.active || player.dead || player.noItems || player.CCed)
			{
				Projectile.Kill();
				return;
			}

			// 结束帧和刀（弹幕）同一帧收手：否则上一帧顶的 itemAnimation=2 还会让原版多画一帧"还在用武器"的手
			float age = Projectile.localAI[0]++;
			if (age >= Duration)
			{
				player.itemAnimation = 0;
				player.itemTime = 0;
				player.heldProj = -1;
				Projectile.Kill();
				return;
			}

			// 整段挥砍期间锁住物品动画与朝向，避免下一刀/转身插进来
			player.itemAnimation = 2;
			player.itemTime = 2;
			player.heldProj = Projectile.whoAmI;
			player.ChangeDir(Projectile.spriteDirection >= 0 ? 1 : -1);

			float t = age / MathF.Max(1f, Duration - 1f);
			int flags = (int)Projectile.localAI[1];

			NightmareSlashMotion.Sample sample = NightmareSlashMotion.Evaluate(
				t, TwoPhase, Projectile.ai[0], Projectile.spriteDirection);

			float bladeRotation = sample.Offset.ToRotation();
			Projectile.rotation = bladeRotation;
			Projectile.scale = sample.Scale;

			player.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full,
				bladeRotation - MathHelper.PiOver2);

			Vector2 hand = GetHandPosition(player, bladeRotation);
			// 本体刀尖：仍用于碰撞/切块/刀尘，保持刀身实体判定
			Projectile.Center = GetBladeTip(hand, bladeRotation, sample.Scale, Projectile.spriteDirection);
			// 拖尾落点：底晕刀尖（DrawBlade 里底辉放大的那份残影），避免拖尾刃边半径跟底晕走、末端却被拉回本体刀尖
			_trailTipLocal = GetGlowTip(hand, bladeRotation, sample.Scale, Projectile.spriteDirection)
				- GetTrailAnchor(player);
			Projectile.velocity = Vector2.Zero;

			// 起手音效
			if ((flags & FlagSound) == 0 && t >= NightmareSlashMotion.SingleWindupEnd)
			{
				SoundEngine.PlaySound(SoundID.Item1 with { Volume = 0.75f, Pitch = -0.18f }, player.Center);
				flags |= FlagSound;
			}

			// 第一刀起手清拖尾，避免从蓄势位置拖过来
			if ((flags & FlagClearTrail) == 0 && t >= NightmareSlashMotion.SingleWindupEnd)
			{
				ClearTrail();
				flags |= FlagClearTrail;
			}

			// 上撩开始前重置无敌帧，让同一敌人两刀都吃满
			if (TwoPhase && (flags & FlagSecondImmunity) == 0 && t >= NightmareSlashMotion.TwoHorizEnd)
			{
				Projectile.ResetLocalNPCHitImmunity();
				Projectile.localNPCHitCooldown = (int)(Duration * 0.35f) + 2;
				flags |= FlagSecondImmunity;
			}

			// 双刀二段：横劈终点立刻沿同一条弧反向扫回；折返点清掉第一段拖尾，避免两段在同一弧上叠加亮斑
			if (TwoPhase && (flags & FlagClearSecondTrail) == 0 && t >= NightmareSlashMotion.TwoHorizEnd)
			{
				ClearTrail();
				flags |= FlagClearSecondTrail;
			}

			// 狂暴：一整套打完甩一道剑气（保留原有剑气形态）
			if (TwoPhase && (flags & FlagWave) == 0 && t >= NightmareSlashMotion.TwoVertEnd)
			{
				SpawnWave(player);
				flags |= FlagWave;
			}

			Projectile.localAI[1] = flags;

			PushTrailPoint(_trailTipLocal, sample.Scale);

			if (sample.Damaging && Main.rand.NextBool(2))
				SpawnBladeDust(hand, Projectile.Center);
		}

		#region 拖尾（NightmareContractSlashTrail：冷紫双亮边 + 雷纹裂隙 + 星屑，外层再叠一圈暗紫光晕）
		private void ClearTrail()
		{
			_trailHead = -1;
			_trailCount = 0;
		}

		/// <summary>
		/// 刀尖贴图坐标经 DrawBlade 同一套 origin/rotation/scale/flip 变换后的世界坐标。
		/// 贴图 58×62，中心原点 (29,31)，刀尖相对中心 (25,-29)。
		/// </summary>
		private static Vector2 GetBladeTip(Vector2 hand, float bladeRotation, float scale, int spriteDirection)
		{
			bool right = spriteDirection >= 0;
			float tipPixelX = BladeCenterX + BladeTipOffsetX;
			float tipPixelY = BladeCenterY + BladeTipOffsetY;
			float localX = right ? tipPixelX - HiltX : HiltX - tipPixelX;
			Vector2 local = new(localX, tipPixelY - HiltY);
			float rotationOffset = right ? RotationOffsetRight : RotationOffsetLeft;
			return hand + local.RotatedBy(bladeRotation + rotationOffset) * (scale * NightmareSlashMotion.BladeScale);
		}

		/// <summary>
		/// 底晕刀尖：<see cref="DrawBlade"/> 里底辉按 <c>drawScale * (1.12 + 0.08 * near)</c> 放大绘制，
		/// 拖尾末端要落在这份「加大残影」的刀尖上，而不是本体刀尖（否则末端会被拉回本体显得吸进去）。
		/// </summary>
		private static Vector2 GetGlowTip(Vector2 hand, float bladeRotation, float scale, int spriteDirection)
		{
			float depth = MathHelper.Clamp((scale - 1f) / NightmareSlashMotion.DepthScale, -1f, 1f);
			float near = (depth + 1f) * 0.5f;
			float glowScale = 1.12f + 0.08f * near;
			return GetBladeTip(hand, bladeRotation, scale * glowScale, spriteDirection);
		}

		/// <summary>屏幕坐标(Y 向下)下：cross &gt; 0 = 顺时针扫弧（across=0 是外侧），否则逆时针。</summary>
		private static float ComputeTrailFlip(List<Vector2> points)
		{
			int count = points.Count;
			if (count < 8)
				return 0f;
			Vector2 a = points[count / 5];
			Vector2 b = points[count / 2];
			Vector2 c = points[count * 4 / 5];
			float cross = (b.X - a.X) * (c.Y - b.Y) - (b.Y - a.Y) * (c.X - b.X);
			return cross >= 0f ? 0f : 1f;
		}

		private void PushTrailPoint(Vector2 point, float depthScale)
		{
			_trailHead = (_trailHead + 1) % TrailPointCount;
			_trailPoints[_trailHead] = point;
			_trailScales[_trailHead] = depthScale;
			if (_trailCount < TrailPointCount)
				_trailCount++;
		}

		private static bool _loggedTrailFallback;

		private void DrawTrail()
		{
			bool customShader = LuxShader.NightmareContractSlashTrail is { IsDisposed: false };
			Effect effect = customShader
				? LuxShader.NightmareContractSlashTrail
				: (LuxShader.BloodSlashTrail ?? LuxShader.RingTrail);
			if (effect is null || effect.IsDisposed)
				return;

			if (!customShader && !_loggedTrailFallback)
			{
				_loggedTrailFallback = true;
				ModLoader.GetMod("Luxcinder")?.Logger.Warn(
					"[NightmareContractSwing] NightmareContractSlashTrail missing; using BloodSlashTrail fallback.");
			}

			float opacity = TrailOpacity(CurrentT());
			if (opacity <= 0.01f)
				return;

			// 伪 3D：刀身随深度缩放 ±30%；每帧把当时的深度 scale 跟拖尾点一起存，
			// 供宽度/明暗按局部深度取值（上撩由近到远时宽度自然大→小，不再用当前帧 scale 整体缩放整条）
			float scaleFactor = Projectile.scale;

			List<Vector2> points = new(_trailCount + 1);
			_rawScales.Clear();
			if (_trailCount > 0)
			{
				int start = (_trailHead - (_trailCount - 1) + TrailPointCount * 2) % TrailPointCount;
				for (int i = 0; i < _trailCount; i++)
				{
					int index = (start + i) % TrailPointCount;
					points.Add(_trailPoints[index]);
					_rawScales.Add(_trailScales[index]);
				}
			}

			points.Add(_trailTipLocal);
			_rawScales.Add(scaleFactor);
			if (points.Count <= 2)
				return;

			TrailSmoothing.Resample(points, _smoothPoints, 96, 0f);
			if (_smoothPoints.Count <= 2)
				return;

			// 再按弧长均分：SmoothStep 末端减速会让参数采样在刀尖处越堆越密，
			// completion 不再对应距离，头部收尖/纹样会被压成折痕。
			TrailSmoothing.ResampleByArcLength(_smoothPoints, _evenPoints, 96, 2f);
			if (_evenPoints.Count <= 2)
				return;

			// 把逐点深度 scale 按同一弧长比例映射到等距输出点（末尾引导点沿用头值）
			TrailSmoothing.SampleScalarByArcFraction(points, _rawScales, _evenPoints.Count,
				Math.Max(2, _evenPoints.Count - 1), _evenScales);

			// 局部坐标 → 世界坐标：整条拖尾按当前玩家锚点整体平移，玩家移动不会拉扯/歪曲几何
			Vector2 anchor = GetTrailAnchor(Owner);
			for (int i = 0; i < _evenPoints.Count; i++)
				_evenPoints[i] += anchor;

			// VFExtra 打包纹理（R=烟流 / G=盘旋丝脊 / B=分叉裂纹，s2 额外雾丝层；CC BY 4.0，见 VFX_LIBRARY）；回退旧 shader 仍给柔白噪
			Texture2D noise = customShader
				? TextureCache.Get("Luxcinder/Assets/Textures/Trails/NightmareVF")
				: TextureCache.Get("Luxcinder/Assets/Textures/SoftNoise");
			if (noise is null || noise.IsDisposed)
				return;
			Texture2D extraNoise = customShader
				? TextureCache.Get("Luxcinder/Assets/Textures/Trails/NightmareVFExtra")
				: null;

			float time = (float)Main.GlobalTimeWrappedHourly + Projectile.whoAmI * 0.37f;

			// 收尖端只占固定弧长（约 0.8 × 头部最大半宽），不能按整条拖尾的比例收尖：
			// 这把武器挥砍扫角很大（横劈 ±100°约 200°），按比例收尖会把几十度的弧段都拉成吸向刀尖的长针。
			float trailLength = 0f;
			for (int i = 1; i < _evenPoints.Count; i++)
				trailLength += Vector2.Distance(_evenPoints[i - 1], _evenPoints[i]);
			float maxHeadWidth = 27f * NightmareSlashMotion.BladeScale * scaleFactor;
			float headFraction = MathHelper.Clamp(maxHeadWidth * 0.80f / MathF.Max(1f, trailLength), 0.025f, 0.20f);

			// XNA MathHelper.SmoothStep(value1, value2, amount) 是两值间插值，不是 GLSL 的 edge0/edge1；
			// 收尖必须用 0→1 的 amount 调它，否则整条带子被压到 ~40% 宽度。
			static float HeadEase(float edge, float completion)
				=> MathHelper.SmoothStep(0f, 1f, MathHelper.Clamp((completion - edge) / (1f - edge), 0f, 1f));

			// 当前 completion 对应的历史局部深度 scale
			float LocalScale(float completion)
			{
				int count = _evenScales.Count;
				if (count == 0)
					return scaleFactor;
				float pos = MathHelper.Clamp(completion, 0f, 1f) * (count - 1);
				int i0 = Math.Min((int)pos, count - 1);
				int i1 = Math.Min(i0 + 1, count - 1);
				return MathHelper.Lerp(_evenScales[i0], _evenScales[i1], pos - i0);
			}

			// 拖尾带半宽（中心线到单侧边缘的距离）
			float TrailWidth(float completion)
			{
				// 宽度跟每点记录时的刀身深度走（近大远小），基准 16→27 只保留轻微头粗尾细：
				// 下劈由远到近自然小→大；上撩由近到远自然大→小，不再被当前帧 scale 整体缩放或反相。
				float width = MathHelper.Lerp(16f, 27f, completion) * NightmareSlashMotion.BladeScale * LocalScale(completion);
				// 刀身位置(head)按固定短弧长收尖到 0：既不是暂停穿帮的平切宽边，也不会被大弧拖成长针
				float headTaper = 1f - HeadEase(1f - headFraction, completion);
				return width * headTaper;
			}

			// 几何中心线就是底晕刀尖路径（_trailTip）；亮刃对齐改由 shader 横截面重映射完成
			// （设计 outer≈0.79 ↔ 物理中心线 0.5），不再平移顶点，避免收尖处法线扭转把带子折起来。
			float flip = customShader ? ComputeTrailFlip(_evenPoints) : 0f;

			// 主月牙：暗靛 → 亮紫，Shader 用 VFExtra 三通道纹理叠冷紫双亮边/虚空裂隙/星屑
			var trail = new LuxPrimitiveTrail(
				completion => TrailWidth(completion),
				completion =>
				{
					Color color = Color.Lerp(new Color(34, 4, 78), new Color(168, 56, 242), completion);
					float core = HeadEase(0.82f, completion);
					color = Color.Lerp(color, new Color(225, 160, 255), core * 0.30f);

					float headFade = 1f - HeadEase(0.94f, completion) * 0.30f;
					// 逐点深度亮度（近亮远暗）烘焙进顶点 alpha，整条拖尾不会随当前帧 depth 一起呼吸
					float localDepth = MathHelper.Clamp((LocalScale(completion) - 1f) / NightmareSlashMotion.DepthScale, -1f, 1f);
					float localNear = (localDepth + 1f) * 0.5f;
					float depthRatio = MathHelper.Lerp(0.70f, 1.06f, localNear) / 0.88f;
					color.A = (byte)MathHelper.Clamp(255f * opacity * MathF.Pow(completion, 1.12f) * headFade * depthRatio, 0f, 255f);
					return color;
				},
				effect, 56, false);

			// 非对称扇刃需要知道当前拖尾是顺时针还是逆时针扫弧（外侧 = across 的哪一侧）；
			// 伪 3D 的深度已经按每个拖尾点烘焙进宽度与顶点 alpha，这里 uScale/uNear 用中性值（1/0.5）
			// 防止整条纹样的缩放和亮度随当前帧刀身 scale 一起抖动。
			if (customShader)
			{
				EffectParameter flipParam = effect.Parameters["uFlip"];
				if (flipParam != null)
					flipParam.SetValue(flip);

				EffectParameter scaleParam = effect.Parameters["uScale"];
				if (scaleParam != null)
					scaleParam.SetValue(1f);
				EffectParameter nearParam = effect.Parameters["uNear"];
				if (nearParam != null)
					nearParam.SetValue(0.5f);
				EffectParameter headParam = effect.Parameters["uHead"];
				if (headParam != null)
					headParam.SetValue(headFraction);
			}

			SpriteBatch spriteBatch = Main.spriteBatch;
			spriteBatch.End();

			// VFExtra 纹理版只用单条主月牙（同 shader 再画宽光晕会把纹理图案放大重影一圈）
			if (customShader)
				trail.Draw(_evenPoints, -Main.screenPosition, noise, extraNoise ?? noise, time);
			else
				trail.Draw(_evenPoints, -Main.screenPosition, noise, time);

			// 手持弹幕在玩家绘制阶段被调用，必须用 Immediate 恢复设备状态（Blend/Sampler/Rasterizer），
			// 否则后续 ArmOverItem 手部层会沿用旧批次状态。
			spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, Main.DefaultSamplerState,
				DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);
		}

		private float TrailOpacity(float t)
		{
			float start = NightmareSlashMotion.SingleWindupEnd;
			float end = TwoPhase ? NightmareSlashMotion.TwoVertEnd : NightmareSlashMotion.SingleHorizEnd;

			if (t < start)
				return 0f;

			if (t < start + 0.04f)
				return MathHelper.Lerp(0f, 1f, (t - start) / 0.04f);

			if (TwoPhase)
			{
				// 横劈收尾的 2~3 tick 把第一段拖尾淡出，到 TwoHorizEnd 清空后第二段重新起笔，折返点不叠色
				float split = NightmareSlashMotion.TwoHorizEnd;
				const float fadeBefore = 0.08f;
				if (t < split && t > split - fadeBefore)
				{
					float p = (t - (split - fadeBefore)) / fadeBefore;
					return 1f - MathHelper.SmoothStep(0f, 1f, p);
				}
			}

			if (t < end)
				return 1f;

			float q = (t - end) / MathF.Max(0.0001f, 1f - end);
			return 1f - MathHelper.SmoothStep(0f, 1f, q);
		}
		#endregion

		private Vector2 GetHandPosition(Player player, float bladeRotation)
		{
			Vector2 hand = player.GetFrontHandPosition(
				Player.CompositeArmStretchAmount.Full, bladeRotation - MathHelper.PiOver2);
			hand.Y += player.gfxOffY;
			return hand;
		}

		/// <summary>拖尾局部坐标系锚点：玩家脚底 + 绘制偏移；整条拖尾随玩家整体平移而不变形。</summary>
		private static Vector2 GetTrailAnchor(Player player)
			=> player.Bottom + new Vector2(0f, player.gfxOffY);

		private void SpawnBladeDust(Vector2 hand, Vector2 tip)
		{
			float along = Main.rand.NextFloat(0.3f, 1f);
			Vector2 pos = Vector2.Lerp(hand, tip, along);
			Vector2 velocity = Main.rand.NextVector2Circular(1.4f, 1.4f);

			Dust dust = Dust.NewDustDirect(pos, 1, 1, DustID.Shadowflame,
				velocity.X, velocity.Y, 120, default, Main.rand.NextFloat(0.8f, 1.2f));
			dust.noGravity = true;
		}

		private void SpawnWave(Player player)
		{
			if (Main.myPlayer != Projectile.owner)
				return;

			Vector2 fallback = new Vector2(player.direction == 0 ? 1f : player.direction, 0f);
			Vector2 aim = (Main.MouseWorld - player.MountedCenter).SafeNormalize(fallback);

			Projectile.NewProjectile(Projectile.GetSource_FromThis(), player.MountedCenter, aim * 10f,
				ModContent.ProjectileType<NightmareContractWave>(),
				(int)(Projectile.damage * 0.5f), Projectile.knockBack * 0.5f, Projectile.owner);
		}

		private float CurrentT()
		{
			return Projectile.localAI[0] / MathF.Max(1f, Duration - 1f);
		}

		private NightmareSlashMotion.Sample CurrentSample()
		{
			return NightmareSlashMotion.Evaluate(CurrentT(), TwoPhase, Projectile.ai[0], Projectile.spriteDirection);
		}

		public override bool? CanDamage()
		{
			return CurrentSample().Damaging;
		}

		public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
		{
			if (!CurrentSample().Damaging)
				return false;

			Player player = Owner;
			if (!player.active || player.dead)
				return false;
				var hand = GetHandPosition(player, Projectile.rotation);

			float collisionPoint = 0f;
			return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(),
				hand, Projectile.Center, NightmareSlashMotion.HitWidth * Projectile.scale, ref collisionPoint);
		}

		public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
		{
			if (Main.myPlayer != Projectile.owner)
				return;

			Player player = Owner;
			if (player.HeldItem?.ModItem is NightmareContract item)
				item.OnHitNPC(player, target, hit, damageDone);

			for (int i = 0; i < 4; i++)
			{
				var velocity = Main.rand.NextVector2Circular(3.2f, 3.2f);
				Dust dust = Dust.NewDustDirect(target.Center, 1, 1, DustID.Shadowflame,
					velocity.X, velocity.Y, 120, default, 1.1f);
				dust.noGravity = true;
			}
		}

		public override void CutTiles()
		{
			Player player = Owner;
			if (!player.active || player.dead)
				return;

			Vector2 hand = GetHandPosition(player, Projectile.rotation);
			Utils.PlotTileLine(hand, Projectile.Center, 18f * Projectile.scale, DelegateMethods.CutTiles);
		}

		public override bool PreDraw(ref Color lightColor)
		{
			Player player = Owner;
			if (!player.active || player.dead)
				return false;

			Texture2D texture = TextureAssets.Item[ModContent.ItemType<NightmareContract>()].Value;
			if (texture is null || texture.IsDisposed)
				return false;

			Vector2 hand = GetHandPosition(player, Projectile.rotation);
			DrawTrail();
			DrawBlade(texture, hand, lightColor, Projectile.rotation, Projectile.scale, Projectile.spriteDirection, 1f);

			return false;
		}

		/// <summary>主挥砍与残影共用的刀身绘制。</summary>
		internal static void DrawBlade(Texture2D texture, Vector2 hand, Color lightColor,
			float bladeRotation, float scale, int spriteDirection, float alpha)
		{
			bool right = spriteDirection >= 0;
			Vector2 origin = right
				? new Vector2(HiltX, HiltY)
				: new Vector2(texture.Width - HiltX, HiltY);
			float rotationOffset = right ? RotationOffsetRight : RotationOffsetLeft;
			SpriteEffects effects = right ? SpriteEffects.None : SpriteEffects.FlipHorizontally;

			Vector2 drawPos = hand - Main.screenPosition;
			Vector2 bladeDir = bladeRotation.ToRotationVector2();

			float depth = MathHelper.Clamp((scale - 1f) / NightmareSlashMotion.DepthScale, -1f, 1f);
			float near = (depth + 1f) * 0.5f;
			float depthLight = MathHelper.Lerp(0.72f, 1.16f, near);
			float drawScale = scale * NightmareSlashMotion.BladeScale;

			Color body = Color.Lerp(lightColor, Color.White, 0.24f) * depthLight * alpha;

			// 速度残影：沿刀身方向拖两片紫色
			for (int i = 1; i <= 2; i++)
			{
				Vector2 ghostPos = drawPos - bladeDir * (6f * NightmareSlashMotion.BladeScale * i);
				Color ghost = new Color(160, 70, 230) * ((0.26f / i) * alpha * MathHelper.Lerp(0.6f, 1f, near));
				Main.EntitySpriteDraw(texture, ghostPos, null, ghost,
					bladeRotation + rotationOffset, origin, drawScale * (1f - 0.07f * i), effects, 0);
			}

			// 紫黑底辉
			Main.EntitySpriteDraw(texture, drawPos, null,
				new Color(120, 40, 190) * (0.34f * alpha * MathHelper.Lerp(0.7f, 1.1f, near)),
				bladeRotation + rotationOffset, origin, drawScale * (1.12f + 0.08f * near), effects, 0);

			Main.EntitySpriteDraw(texture, drawPos, null, body,
				bladeRotation + rotationOffset, origin, drawScale, effects, 0);
		}
	}
}
