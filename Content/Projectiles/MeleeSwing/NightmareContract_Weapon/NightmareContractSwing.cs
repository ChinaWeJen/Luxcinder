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
		private const float RotationOffsetRight = -NightmareSlashMotion.BladeAxisRight;
		private const float RotationOffsetLeft = -NightmareSlashMotion.BladeAxisLeft;

		private const int FlagSound = 1 << 0;
		private const int FlagSecondImmunity = 1 << 1;
		private const int FlagWave = 1 << 2;
		private const int FlagClearTrail = 1 << 3;

		// 拖尾点（不依赖 Projectile.oldPos：held projectile 的 oldPos 可能不更新）
		private const int TrailPointCount = 14;
		private readonly Vector2[] _trailPoints = new Vector2[TrailPointCount];
		private int _trailHead = -1;
		private int _trailCount;
		private readonly List<Vector2> _smoothPoints = new();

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
			Projectile.Center = hand + sample.Offset;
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

			// 狂暴：一整套打完甩一道剑气（保留原有剑气形态）
			if (TwoPhase && (flags & FlagWave) == 0 && t >= NightmareSlashMotion.TwoVertEnd)
			{
				SpawnWave(player);
				flags |= FlagWave;
			}

			Projectile.localAI[1] = flags;

			PushTrailPoint(Projectile.Center);

			if (sample.Damaging && Main.rand.NextBool(2))
				SpawnBladeDust(hand, Projectile.Center);
		}

		#region 拖尾（NightmareContractSlashTrail：冷紫双亮边 + 雷纹裂隙 + 星屑，外层再叠一圈暗紫光晕）
		private void ClearTrail()
		{
			_trailHead = -1;
			_trailCount = 0;
		}

		private void PushTrailPoint(Vector2 point)
		{
			_trailHead = (_trailHead + 1) % TrailPointCount;
			_trailPoints[_trailHead] = point;
			if (_trailCount < TrailPointCount)
				_trailCount++;
		}

		private const string AeMapPrefix = "NightmareContractTrail";
		private static bool _loggedTrailFallback;

		private void DrawTrail()
		{
			Effect customEffect = LuxShader.NightmareContractSlashTrail;
			bool customShader = customEffect is { IsDisposed: false };
			SlashTrailArtMaps aeMaps = null;
			bool aeReady = customShader
				&& SlashTrailArtMaps.TryLoad(AeMapPrefix, out aeMaps)
				&& aeMaps != null
				&& aeMaps.TryBind(customEffect);
			Effect effect = aeReady ? customEffect : (LuxShader.BloodSlashTrail ?? LuxShader.RingTrail);
			if (effect is null || effect.IsDisposed)
				return;

			if (!aeReady && !_loggedTrailFallback)
			{
				_loggedTrailFallback = true;
				ModLoader.GetMod("Luxcinder")?.Logger.Warn(
					"[NightmareContractSwing] NightmareContractSlashTrail or AE baked maps missing; using BloodSlashTrail fallback.");
			}

			float opacity = TrailOpacity(CurrentT());
			if (opacity <= 0.01f)
				return;

			List<Vector2> points = new(_trailCount + 1);
			if (_trailCount > 0)
			{
				int start = (_trailHead - (_trailCount - 1) + TrailPointCount * 2) % TrailPointCount;
				for (int i = 0; i < _trailCount; i++)
					points.Add(_trailPoints[(start + i) % TrailPointCount]);
			}

			points.Add(Projectile.Center);
			if (points.Count <= 2)
				return;

			TrailSmoothing.Resample(points, _smoothPoints, 56, 2f);
			if (_smoothPoints.Count <= 2)
				return;

			// AE shader 用分形杂色做轻微脉动（R=fBm / G=ridged）；回退旧 shader 仍给柔白噪
			Texture2D noise = aeReady
				? ProceduralNoises.FractalNoise
				: TextureCache.Get("Luxcinder/Assets/Textures/SoftNoise");
			if (noise is null || noise.IsDisposed)
				return;

			float scaleFactor = 0.85f + 0.15f * Projectile.scale;
			float time = (float)Main.GlobalTimeWrappedHourly + Projectile.whoAmI * 0.37f;

			// 主月牙：暗靛 → 亮紫；主体/光边/裂隙/星屑由 AE 烘焙贴图给出
			// XNA 的 MathHelper.SmoothStep(value1, value2, amount) 是「在两值间平滑插值」，
			// 不是 GLSL 的 edge0/edge1；要收尖必须用 0→1 的 amount 调它。
			static float HeadEase(float edge, float completion)
				=> MathHelper.SmoothStep(0f, 1f, MathHelper.Clamp((completion - edge) / (1f - edge), 0f, 1f));

			float MainWidth(float completion)
			{
				float width = MathHelper.Lerp(6f, 27f, completion) * NightmareSlashMotion.BladeScale;
				float headTaper = 1f - HeadEase(0.94f, completion) * 0.60f;
				return width * headTaper * scaleFactor;
			}

			Color MainColor(float completion)
			{
				Color color = Color.Lerp(new Color(34, 4, 78), new Color(168, 56, 242), completion);
				float core = HeadEase(0.82f, completion);
				color = Color.Lerp(color, new Color(225, 160, 255), core * 0.30f);

				float headFade = 1f - HeadEase(0.94f, completion) * 0.30f;
				color.A = (byte)(255 * opacity * MathF.Pow(completion, 1.12f) * headFade);
				return color;
			}

			// 外层暗紫光晕：宽一圈、低透明度，只走 AE shader 的 uHaloPass 泛光输出
			float HaloWidth(float completion)
			{
				float width = MathHelper.Lerp(10f, 43f, completion) * NightmareSlashMotion.BladeScale;
				float headTaper = 1f - HeadEase(0.92f, completion) * 0.70f;
				return width * headTaper * scaleFactor;
			}

			Color HaloColor(float completion)
			{
				Color color = Color.Lerp(new Color(28, 4, 66), new Color(96, 26, 168), completion);
				float headFade = 1f - HeadEase(0.92f, completion) * 0.40f;
				color.A = (byte)(255 * opacity * MathF.Pow(completion, 1.35f) * 0.40f * headFade);
				return color;
			}

			SpriteBatch spriteBatch = Main.spriteBatch;
			spriteBatch.End();

			if (aeReady)
			{
				// AE 约定：AlphaBlend + 预乘 alpha（不走拖尾批次的 Additive）
				AeSlashTrailRenderer.Draw(_smoothPoints, -Main.screenPosition, HaloWidth, HaloColor, effect, noise, time, 1f);
				AeSlashTrailRenderer.Draw(_smoothPoints, -Main.screenPosition, MainWidth, MainColor, effect, noise, time, 0f);
			}
			else
			{
				var trail = new LuxPrimitiveTrail(MainWidth, MainColor, effect, 56, false);
				trail.Draw(_smoothPoints, -Main.screenPosition, noise, time);
			}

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
