using System;
using System.Collections.Generic;
using Luxcinder.Assets.Register;
using Luxcinder.Common.Graphics;
using Luxcinder.Content.NPCs.Bosses.NightmaresNucleus.LinkedEntities;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Projectiles.NightmareCore
{
	/// <summary>
	/// 困梦谣言召唤出的「恍惚之握」头（2026-12-09 改版）。
	/// <para>
	/// 现在的行为：**召唤出来直冲施法时的光标位置，穿过光标后不消散、继续沿同方向飞行**
	/// 一段距离（<see cref="FreeFlightTicks"/> 帧），一路上扫到的每个敌人各吃
	/// <b>200 点固定伤害</b>（`NPC.HitInfo` 直接给最终数值，不吃防御/暴击/伤害加成），
	/// 可以穿透多个敌人；飞完这一段才自行消散。
	/// 体节与尾巴仍然按星尘龙式跟随链拖动，只负责表现。
	/// </para>
	/// <para>
	/// 绘制与梦魇核心的握完全一致：复用 <see cref="GraspDraw"/> 的同一套数值
	/// （辉光色 108,24,166 / 1.08 倍外扩 / 头部垂直镜像 / 0.15 翻面滞回）。
	/// </para>
	/// </summary>
	public sealed class DreamRumorGrasp : ModProjectile
	{
		public const int BodyCount = 5;

		private const int Life = 420;

		/// <summary>冲刺速度（px/帧）。</summary>
		private const float FlySpeed = 20f;

		/// <summary>到达判定半径。</summary>
		private const float ArriveRadius = 28f;

		/// <summary>落点伤害半径（扫过敌人时的判定半径）。</summary>
		private const float BlastRadius = 64f;

		/// <summary>固定伤害（不受任何加成/减伤影响）。</summary>
		private const int FixedDamage = 200;

		/// <summary>没飞到光标时，最多追这么多帧就放弃转向、沿当前方向继续飞。</summary>
		private const int TimeoutTicks = 150;

		/// <summary>穿过光标后继续直飞的帧数（90t ≈ 1800px）。</summary>
		private const int FreeFlightTicks = 90;

		/// <summary>头部翻面滞回阈值，与 <c>NucleusDazedGrasp.UpdateOrientation</c> 一致。</summary>
		private const float OrientationFlipThreshold = 0.15f;

		private bool _targetReady;
		private Vector2 _target;
		private int _age;

		/// <summary>当前飞行方向；穿过光标后锁死不再转向。</summary>
		private Vector2 _flyDirection = -Vector2.UnitY;

		/// <summary>是否已经飞过光标（之后进入直线续飞阶段）。</summary>
		private bool _passedTarget;

		/// <summary>穿过光标后已经飞了多少帧。</summary>
		private int _freeFlightAge;

		/// <summary>已经结算过伤害的敌人（穿透用的去重表，只在主人端有意义）。</summary>
		private readonly HashSet<int> _hitNPCs = new();

		public override string Texture =>
			"Luxcinder/Content/NPCs/Bosses/NightmaresNucleus/LinkedEntities/DazedGrasp/NucleusDazedGrasp";

		public override void SetDefaults()
		{
			Projectile.width = 70;
			Projectile.height = 52;
			Projectile.aiStyle = -1;
			// 伤害由 AI 里手动结算（固定 200，每个敌人一次），所以本体不开接触伤害。
			Projectile.friendly = false;
			Projectile.hostile = false;
			Projectile.DamageType = DamageClass.Default;
			Projectile.penetrate = -1;
			Projectile.tileCollide = false;
			Projectile.ignoreWater = true;
			Projectile.timeLeft = Life;
			Projectile.netImportant = true;
			Projectile.Opacity = 0f;
		}

		public override bool? CanDamage() => false;

		public override void AI()
		{
			Player player = Main.player[Projectile.owner];
			if (!player.active || player.dead)
			{
				Projectile.Kill();
				return;
			}

			Vector2 playerCenter = player.Center;

			if (Projectile.localAI[0] == 0f)
			{
				Projectile.localAI[0] = 1f;
				_targetReady = false;
				_age = 0;
				SpawnChain();
			}

			Projectile.Opacity = MathHelper.Min(1f, Projectile.Opacity + 0.10f);

			// ---- 目标：施法时的光标位置（只在主人端取，再用 ai[0..1] 同步）----
			if (!_targetReady)
			{
				_targetReady = true;

				if (Projectile.owner == Main.myPlayer)
				{
					_target = Main.MouseWorld;
					Projectile.ai[0] = _target.X;
					Projectile.ai[1] = _target.Y;
					Projectile.netUpdate = true;
				}
				else
				{
					_target = new Vector2(Projectile.ai[0], Projectile.ai[1]);
					if (_target == Vector2.Zero)
						_target = playerCenter + Vector2.UnitX * 160f;
				}
			}

			_age++;

			Vector2 toTarget = _target - Projectile.Center;
			float distance = toTarget.Length();

			// ---- 追踪光标：到达/穿过之后就不再转向，锁死方向继续飞 ----
			if (!_passedTarget)
			{
				if (distance > 0.001f)
					_flyDirection = toTarget / distance;

				// 进到判定圈里 / 已经飞过头（点积转负）/ 追太久，都算"穿过光标"
				if (distance <= ArriveRadius
					|| Vector2.Dot(toTarget, _flyDirection) < 0f
					|| _age >= TimeoutTicks)
				{
					_passedTarget = true;
					_freeFlightAge = 0;
				}
			}
			else if (++_freeFlightAge >= FreeFlightTicks)
			{
				// 续飞结束：自然消散（OnKill 撒粉尘）
				Projectile.Kill();
				return;
			}

			Projectile.velocity = _flyDirection * FlySpeed;

			UpdateOrientation(_flyDirection);

			// 一路上扫到的敌人各吃一次 200 固定伤害，本体不消失（穿透）
			TryHitNPCs();

			if (!Main.dedServ && Main.rand.NextBool(3))
			{
				Dust dust = Dust.NewDustDirect(Projectile.Center + Main.rand.NextVector2Circular(26f, 18f), 1, 1,
					Main.rand.NextBool(2) ? DustID.Shadowflame : DustID.PurpleTorch,
					-Projectile.velocity.X * 0.08f, -Projectile.velocity.Y * 0.08f, 100, default, 1.15f);
				dust.noGravity = true;
			}
		}

		/// <summary>与 <c>NucleusDazedGrasp.UpdateOrientation</c> 完全相同的翻面滞回 + 旋转。</summary>
		private void UpdateOrientation(Vector2 direction)
		{
			direction = direction.SafeNormalize(-Vector2.UnitY);

			if (Projectile.spriteDirection == 0)
				Projectile.spriteDirection = 1;

			if (Projectile.spriteDirection == -1)
			{
				if (direction.X >= OrientationFlipThreshold)
					Projectile.spriteDirection = 1;
			}
			else if (direction.X <= -OrientationFlipThreshold)
			{
				Projectile.spriteDirection = -1;
			}

			Projectile.rotation = Projectile.spriteDirection == -1
				? direction.ToRotation()
				: (-direction).ToRotation();
		}

		/// <summary>扫过式接触伤害：范围内每个敌人各结算一次 200 固定伤害，本体继续飞。</summary>
		private void TryHitNPCs()
		{
			// 主人在自己端结算（单人与联机都正确）；伤害数值是最终值，不走任何加成。
			if (Projectile.owner != Main.myPlayer)
				return;

			float radiusSq = BlastRadius * BlastRadius;

			for (int i = 0; i < Main.maxNPCs; i++)
			{
				NPC npc = Main.npc[i];
				if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
					continue;
				if (_hitNPCs.Contains(i))
					continue;
				if (Vector2.DistanceSquared(npc.Center, Projectile.Center) > radiusSq)
					continue;

				_hitNPCs.Add(i);

				NPC.HitInfo hit = new()
				{
					Damage = FixedDamage,
					Knockback = 7f,
					HitDirection = npc.Center.X >= Projectile.Center.X ? 1 : -1,
					Crit = false,
					DamageType = DamageClass.Default,
				};

				npc.StrikeNPC(hit);

				if (!Main.dedServ)
				{
					for (int d = 0; d < 10; d++)
					{
						Vector2 dir = Main.rand.NextVector2Circular(1f, 1f);
						Dust dust = Dust.NewDustPerfect(npc.Center + dir * Main.rand.NextFloat(4f, 34f),
							Main.rand.NextBool(3) ? DustID.PurpleTorch : DustID.Shadowflame,
							dir * Main.rand.NextFloat(1.6f, 4.6f), 100, default,
							Main.rand.NextFloat(1.1f, 1.6f));
						dust.noGravity = true;
					}
				}
			}
		}

		private void SpawnChain()
		{
			if (Projectile.owner != Main.myPlayer)
				return;

			int previous = Projectile.whoAmI;
			for (int i = 1; i <= BodyCount; i++)
			{
				previous = Projectile.NewProjectile(Projectile.GetSource_FromThis(), Projectile.Center, Vector2.Zero,
					ModContent.ProjectileType<DreamRumorGraspBody>(), 0, 0f, Projectile.owner, previous, i);
			}

			Projectile.NewProjectile(Projectile.GetSource_FromThis(), Projectile.Center, Vector2.Zero,
				ModContent.ProjectileType<DreamRumorGraspTail>(), 0, 0f, Projectile.owner, previous, BodyCount + 1);
		}

		public override void OnKill(int timeLeft)
		{
			if (Main.dedServ)
				return;

			for (int i = 0; i < 14; i++)
			{
				Dust dust = Dust.NewDustDirect(Projectile.Center, 1, 1, DustID.Shadowflame,
					Main.rand.NextFloat(-3.4f, 3.4f), Main.rand.NextFloat(-3.4f, 3.4f), 100, default, 1.2f);
				dust.noGravity = true;
			}
		}

		public override bool PreDraw(ref Color lightColor)
		{
			Texture2D head = TextureCache.Get(Texture);
			if (head is null || head.IsDisposed)
				return false;

			// 与梦魇核心的握同一套绘制（头：垂直镜像）
			GraspDraw.DrawProjectile(head, Projectile.Center, Projectile.rotation, Projectile.scale,
				Projectile.spriteDirection, Projectile.Opacity, verticalMirror: true);

			return false;
		}
	}

	/// <summary>恍惚之握的体节：跟着上一节、不造成伤害。</summary>
	public sealed class DreamRumorGraspBody : ModProjectile
	{
		public override string Texture =>
			"Luxcinder/Content/NPCs/Bosses/NightmaresNucleus/LinkedEntities/DazedGrasp/NucleusDazedGraspBody";

		public override void SetDefaults()
		{
			Projectile.width = 22;
			Projectile.height = 40;
			Projectile.aiStyle = -1;
			Projectile.friendly = false;
			Projectile.hostile = false;
			Projectile.penetrate = -1;
			Projectile.tileCollide = false;
			Projectile.ignoreWater = true;
			Projectile.timeLeft = 2;
			Projectile.netImportant = true;
		}

		public override bool ShouldUpdatePosition() => false;

		public override bool? CanDamage() => false;

		public override void AI()
		{
			Projectile.timeLeft = 2;
			DreamRumorGraspChain.Follow(Projectile);
		}

		public override bool PreDraw(ref Color lightColor)
		{
			Texture2D texture = TextureCache.Get(Texture);
			if (texture is null || texture.IsDisposed)
				return false;

			// 体节：和梦魇核心一样不做垂直镜像
			GraspDraw.DrawProjectile(texture, Projectile.Center, Projectile.rotation, Projectile.scale,
				Projectile.spriteDirection, Projectile.Opacity, verticalMirror: false);

			return false;
		}
	}

	/// <summary>恍惚之握的尾巴：跟着最后一节体节，不造成伤害。</summary>
	public sealed class DreamRumorGraspTail : ModProjectile
	{
		public override string Texture =>
			"Luxcinder/Content/NPCs/Bosses/NightmaresNucleus/LinkedEntities/DazedGrasp/NucleusDazedGraspTail";

		public override void SetDefaults()
		{
			Projectile.width = 40;
			Projectile.height = 40;
			Projectile.aiStyle = -1;
			Projectile.friendly = false;
			Projectile.hostile = false;
			Projectile.penetrate = -1;
			Projectile.tileCollide = false;
			Projectile.ignoreWater = true;
			Projectile.timeLeft = 2;
			Projectile.netImportant = true;
		}

		public override bool ShouldUpdatePosition() => false;

		public override bool? CanDamage() => false;

		public override void AI()
		{
			Projectile.timeLeft = 2;
			DreamRumorGraspChain.Follow(Projectile);
		}

		public override bool PreDraw(ref Color lightColor)
		{
			Texture2D texture = TextureCache.Get(Texture);
			if (texture is null || texture.IsDisposed)
				return false;

			GraspDraw.DrawProjectile(texture, Projectile.Center, Projectile.rotation, Projectile.scale,
				Projectile.spriteDirection, Projectile.Opacity, verticalMirror: false);

			return false;
		}
	}

	/// <summary>
	/// 链式跟随：照原版星尘龙的体节分支（贴上一节后方、朝向差 10% 平滑）。
	/// <para>
	/// 节间距不再用原版的固定 <c>16 * scale</c>，改抄 <c>NucleusDazedGrasp.GetLinkDistance</c> 的
	/// 「<c>0.38 × (上一节宽 + 本节宽)</c>」——头 92 / 体节 22 / 尾 108 三种宽度差得太多，
	/// 用统一 16px 会让头、尾和体节全挤成一坨（看起来像同一张图叠了好几层）。
	/// </para>
	/// </summary>
	internal static class DreamRumorGraspChain
	{
		// 与 NucleusDazedGrasp 完全同一套宽度常量，保证和 Boss 那两条握的节距一致
		private const float SegmentSpacingFactor = 0.38f;
		private const float HeadWidth = 92f;
		private const float BodyWidth = 22f;
		private const float TailWidth = 108f;

		public static void Follow(Projectile segment)
		{
			int parentIndex = (int)segment.ai[0];
			if (parentIndex < 0 || parentIndex >= Main.maxProjectiles)
			{
				segment.Kill();
				return;
			}

			Projectile parent = Main.projectile[parentIndex];
			bool parentValid = parent.active
				&& (parent.type == ModContent.ProjectileType<DreamRumorGrasp>()
					|| parent.type == ModContent.ProjectileType<DreamRumorGraspBody>());
			if (!parentValid)
			{
				segment.Kill();
				return;
			}

			float parentScale = MathHelper.Clamp(parent.scale, 0f, 50f);
			float parentWidth = parent.type == ModContent.ProjectileType<DreamRumorGrasp>() ? HeadWidth : BodyWidth;
			float ownWidth = segment.type == ModContent.ProjectileType<DreamRumorGraspTail>() ? TailWidth : BodyWidth;
			float spacing = SegmentSpacingFactor * (parentWidth + ownWidth) * parentScale;

			Vector2 link = parent.Center - segment.Center;

			// 头的 rotation 不等于真实朝向：它朝右时 spriteDirection = 1、rotation = 朝向 + π
			// （GraspDraw 的 verticalMirror 反过来补），拿它做转向平滑会把第一节体节拧到一边。
			// Boss 那边链子用的是 ChainHeading（真实朝向），这里头就用速度方向对齐。
			float parentHeading = parent.type == ModContent.ProjectileType<DreamRumorGrasp>()
				? parent.velocity.ToRotation()
				: parent.rotation;

			if (link.LengthSquared() < 1f)
			{
				// 刚生成时体节和头重合，link 退化；用父节朝向当兜底（Boss 链子同款处理）
				link = parentHeading.ToRotationVector2();
			}
			else if (parentHeading != segment.rotation)
			{
				// 原版：与父节朝向有差时，把连线本身转 10%（链子转弯更柔和）
				link = link.RotatedBy(MathHelper.WrapAngle(parentHeading - segment.rotation) * 0.1f);
			}

			segment.Center = parent.Center - Vector2.Normalize(link) * spacing;

			// 我们贴图的长轴是 X（Boss 那套约定），所以不加原版的 +Pi/2
			segment.rotation = link.ToRotation();
			segment.scale = parentScale;
			// Boss 的体节恒为 spriteDirection = 1：旋转已经负责朝向，再按 link.X 翻面会把
			// 非对称的尾鳍镜像成"朝前"，看起来像尾巴和体节叠了一份
			segment.spriteDirection = 1;
			segment.Opacity = parent.Opacity;
			segment.velocity = Vector2.Zero;
		}
	}
}
