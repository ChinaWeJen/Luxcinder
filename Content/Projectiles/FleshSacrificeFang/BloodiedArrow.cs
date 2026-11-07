using System;
using Terraria;
using Terraria.ModLoader;
using Microsoft.Xna.Framework;
using Terraria.ID;
using Terraria.DataStructures;
using Terraria.Audio;
using Terraria.Graphics;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Luxcinder.Assets.Register;
using Luxcinder.Common.Graphics;
using Luxcinder.Common.Graphics.Particles;

namespace Luxcinder.Content.Projectiles.FleshSacrificeFang
{
	// 右键照抄梦魇的 
	public class BloodiedArrow : ModProjectile
	{
		public int WeaponDamage { get => (int)Projectile.ai[0]; set => Projectile.ai[0] = value; }

		public override string Texture => "Luxcinder/Content/Projectiles/CorruptedFilthArrowProjectile";

		public override void SetStaticDefaults()
		{
			Main.projFrames[Projectile.type] = 1;
			ProjectileID.Sets.TrailCacheLength[Type] = 20;
			ProjectileID.Sets.TrailingMode[Type] = 2;
		}

		// 出生播种轨迹：否则前 20 帧带子从世界原点甩过来（抄 MaliceBullet.cs:46-51）
		public override void OnSpawn(IEntitySource source)
		{
			for (int i = 0; i < Projectile.oldPos.Length; i++)
				Projectile.oldPos[i] = Projectile.position;

			base.OnSpawn(source);
		}

		public override void SetDefaults()
		{
			Projectile.width = 12;
			Projectile.height = 12;
			Projectile.friendly = true;
			Projectile.hostile = false;
			Projectile.DamageType = DamageClass.Ranged;

			Projectile.penetrate = 3;   // 抄梦魇：可穿透 3 个敌人，之后仍能撞墙触发荆棘
			Projectile.timeLeft = 600;
			Projectile.ignoreWater = true;
			Projectile.tileCollide = true;
			Projectile.extraUpdates = 1;
		}

		public override bool PreDraw(ref Color lightColor)
		{
			
			Effect trailEffect = LuxShader.FilthArrow;
			if (trailEffect is null || trailEffect.IsDisposed)
				return true;

			var noise = ModContent.Request<Texture2D>("Luxcinder/Assets/Textures/SoftNoise", AssetRequestMode.ImmediateLoad).Value;
			float age = 600f - Projectile.timeLeft;
			float enter = Utils.GetLerpValue(0f, 12f, age, true);

			var trail = new LuxPrimitiveTrail(
				completionRatio => MathHelper.SmoothStep(10f, 2f, completionRatio) * (0.2f + 0.8f * enter),
				completionRatio => Color.Lerp(new Color(255, 80, 60), new Color(70, 0, 0), completionRatio) * enter,
				trailEffect);

			var spriteBatch = Main.spriteBatch;
			spriteBatch.End();

			var points = new Vector2[Projectile.oldPos.Length + 1];
			points[0] = Projectile.position;
			for (int i = 0; i < Projectile.oldPos.Length; i++)
				points[i + 1] = Projectile.oldPos[i];

			
			trail.Draw(points, Projectile.Size * 0.5f - Main.screenPosition, noise,
				(float)Main.time * 0.5f + Projectile.whoAmI * 0.37f);

			spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.Additive, Main.DefaultSamplerState, DepthStencilState.None, RasterizerState.CullNone, null, Main.GameViewMatrix.TransformationMatrix);

			
			var diamond = LuxTexture.Particle_DiamondBloom.Value;
			spriteBatch.Draw(diamond, Projectile.Center - Main.screenPosition, null,
				new Color(255, 90, 70, 220),
				Projectile.velocity.ToRotation() + MathHelper.PiOver2,
				diamond.Size() * 0.5f,
				new Vector2(0.30f, 0.55f), SpriteEffects.None, 0f);

			spriteBatch.Draw(diamond, Projectile.Center - Main.screenPosition, null,
				new Color(255, 190, 170, 230),
				Projectile.velocity.ToRotation() + MathHelper.PiOver2,
				diamond.Size() * 0.5f,
				new Vector2(0.16f, 0.30f), SpriteEffects.None, 0f);

			return false;
		}

		public override void AI()
		{
			// 注意：没有重力（需求：右键箭矢不落）
			Projectile.rotation = Projectile.velocity.ToRotation();

			// 轻微追踪：400px 内最近敌人，强度随距离衰减（照抄梦魇）
			float maxDetectRadius = 400f;
			float baseLerpFactor = 0.05f;

			NPC closestNPC = FindClosestNPC(Projectile.Center, maxDetectRadius);
			if (closestNPC != null)
			{
				float distance = Vector2.Distance(closestNPC.Center, Projectile.Center);
				float distanceFactor = 50f / Math.Max(50f, distance);
				float lerpFactor = baseLerpFactor * distanceFactor;

				float projSpeed = Projectile.velocity.Length();
				Vector2 desiredVelocity = (closestNPC.Center - Projectile.Center).SafeNormalize(Vector2.Zero) * projSpeed;
				Projectile.velocity = Vector2.Lerp(Projectile.velocity, desiredVelocity, lerpFactor);

				// 追踪会改方向，重算一次朝向
				Projectile.rotation = Projectile.velocity.ToRotation();
			}

			// 血红拖尾粒子（对应梦魇的紫焰 + 腐化粒子）
			if (Main.rand.NextBool(1))
			{
				Dust dust = Dust.NewDustDirect(Projectile.position, Projectile.width, Projectile.height, BloodDust.Type, Projectile.velocity.X * 0.1f, Projectile.velocity.Y * 0.1f, 100, default, 1.3f);
				dust.noGravity = true;
				dust.velocity *= 0.2f;
			}

			if (Main.rand.NextBool(3))
			{
				Dust dust2 = Dust.NewDustDirect(Projectile.position, Projectile.width, Projectile.height, DustID.Crimson, 0f, 0f, 150, default, 1.1f);
				dust2.noGravity = true;
			}
		}

		public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
		{
			// 红色版不玩溃烂，挂流血（时长跟触手对齐）
			target.AddBuff(BuffID.Bleeding, Main.rand.Next(240, 480));

			SpawnBloodMist();
		}

		public override bool OnTileCollide(Vector2 oldVelocity)
		{
			SpawnBloodMist();

			// 撞墙：根扎在墙面上，朝最近敌人（没敌人就朝玩家）长一根血荆棘
			SpawnBloodThorn(Projectile.GetSource_FromThis(), Projectile.Center, oldVelocity, (int)Projectile.ai[0], Projectile.knockBack, Projectile.owner);

			return true;
		}

		/// <summary>
		/// 直接召唤原版血荆棘弹幕（ProjectileID.SharpTears = 756），
		/// 贴图/分层/淡入淡出/发光全交给原版自己画，不再自己切 6 帧贴图。
		/// 尺寸固定取原版上限 1.1（判定 220px），有够得着的敌人 → 朝它；没有 → 朝玩家反刺。
		/// </summary>
		private static void SpawnBloodThorn(IEntitySource source, Vector2 hitPoint, Vector2 velocity, int damage, float knockback, int owner)
		{
			Vector2 dir = velocity.SafeNormalize(-Vector2.UnitY);

			// 找真正的墙面：从命中点沿入射方向探，第一块实心砖就是墙皮。
			// 之前直接用「命中点 - 16px」，等于把刺往屋里拽了一整根贴图，所以会跟墙留缝。
			Vector2 surface = hitPoint;
			for (float d = 2f; d <= 40f; d += 2f)
			{
				Vector2 probe = hitPoint + dir * d;
				if (Collision.SolidCollision(probe - Vector2.One, 2, 2))
				{
					surface = probe;
					break;
				}
			}

			// 刺是绕 Center 画的，再往墙里压 4px，刺根就埋在砖里，不会浮空
			Vector2 root = surface + dir * 4f;

			// 原版 756 的判定长度 = 200 * ai[1]，ai[1] 在 0.6~1.1 间随机意味着
			// 短刺只有 120px，经常「看着够到了、判定差一截」。统一取原版上限 1.1 → 220px。
			const float sizeFactor = 1.1f;
			float reach = 200f * sizeFactor;

			// 优先挑够得着的敌人；一个都没有就回到「朝玩家反刺」，别对着 1600px 外的怪瞎指
			Player player = Main.player[owner];
			NPC target = FindClosestNPC(root, reach);
			Vector2 aim = target != null
				? (target.Center - root).SafeNormalize(dir)
				: (player.Center - root).SafeNormalize(-dir);

			Projectile.NewProjectile(source, root, aim, ProjectileID.SharpTears, damage, knockback, owner, 0f, sizeFactor);
		}

		/// <summary>命中的球形血雾：绕命中点撒一圈雾团，膨胀淡出叠成雾球。</summary>
		private void SpawnBloodMist()
		{
			Vector2 center = Projectile.Center;
			const int puffCount = 14;

			for (int i = 0; i < puffCount; i++)
			{
				// 均分 + 抖动，避免花瓣纹
				float angle = MathHelper.TwoPi * i / puffCount + Main.rand.NextFloat(-0.2f, 0.2f);
				Vector2 dir = angle.ToRotationVector2();
				Vector2 offset = dir * Main.rand.NextFloat(0f, 8f);
				Vector2 velocity = dir * Main.rand.NextFloat(0.5f, 2.2f);

				Color color = Color.Lerp(new Color(180, 25, 22), new Color(255, 105, 85), Main.rand.NextFloat());

				new BloodMistParticle(center + offset, velocity, color, Main.rand.Next(20, 32),
					Main.rand.NextFloat(0.26f, 0.44f), Main.rand.NextFloat(0.012f, 0.022f), 0.85f, angle).Spawn();
			}

			Lighting.AddLight(center, new Color(200, 40, 40).ToVector3() * 0.8f);
			SoundEngine.PlaySound(SoundID.Item9 with { Pitch = 0.2f }, center);
		}

		public override void OnKill(int timeLeft)
		{
			for (int i = 0; i < 12; i++)
			{
				Dust dust = Dust.NewDustDirect(Projectile.position, Projectile.width, Projectile.height, BloodDust.Type, Main.rand.NextFloat(-3f, 3f), Main.rand.NextFloat(-3f, 3f), 100, default, 1.5f);
				dust.noGravity = true;
			}
		}

		public override Color? GetAlpha(Color lightColor)
		{
			return new Color(255, 150, 130, 180);
		}

		private static NPC FindClosestNPC(Vector2 from, float maxDetectDistance)
		{
			NPC closestNPC = null;
			float sqrMaxDetectDistance = maxDetectDistance * maxDetectDistance;

			for (int k = 0; k < Main.maxNPCs; k++)
			{
				NPC target = Main.npc[k];
				if (target.CanBeChasedBy())
				{
					float sqrDistanceToTarget = Vector2.DistanceSquared(target.Center, from);

					if (sqrDistanceToTarget < sqrMaxDetectDistance)
					{
						sqrMaxDetectDistance = sqrDistanceToTarget;
						closestNPC = target;
					}
				}
			}

			return closestNPC;
		}
	}
}
