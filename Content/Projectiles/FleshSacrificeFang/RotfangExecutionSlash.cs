using System;
using System.Collections.Generic;
using Luxcinder.Assets.Register;
using Luxcinder.Common;
using Luxcinder.Common.Graphics;
using Luxcinder.Content.Buffs;
using Luxcinder.Content.Players;
using Luxcinder.Phantom;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Projectiles.FleshSacrificeFang
{
	/// <summary>
	/// 腐牙匕首的处决斩击：在目标身上结算一次必定暴击的伤害，并施加碎甲 / 深度创伤。
	/// 只命中被处决的那一个目标（ai[0] = whoAmI），视觉是一道紫色新月弧。
	/// </summary>
	public sealed class RotfangExecutionSlash : ModProjectile
	{
		public override string Texture =>
			"Luxcinder/Content/Items/BOSS_Booty/FleshSacrificeFang/RotfangDagger";

		private const int Life = 24;
		private const float ArcRadius = 58f;
		private readonly List<Vector2> _smoothPoints = new();
		// 处决弧朝向在生成时锁定：之后玩家移动/被惯性推走不再改变月牙几何
		private float _baseAngle;
		private bool _baseAngleReady;

		public override void SetDefaults()
		{
			Projectile.width = 8;
			Projectile.height = 8;
			Projectile.aiStyle = -1;
			Projectile.friendly = true;
			Projectile.hostile = false;
			Projectile.penetrate = -1;
			Projectile.tileCollide = false;
			Projectile.ignoreWater = true;
			Projectile.DamageType = DamageClass.Melee;
			Projectile.usesLocalNPCImmunity = true;
			Projectile.localNPCHitCooldown = 9999;
			Projectile.timeLeft = Life;
			Projectile.CritChance = 100; // 必定暴击
		}

		public override void OnSpawn(IEntitySource source)
		{
			Player owner = Main.player[Projectile.owner];
			_baseAngle = owner.active
				? (Projectile.Center - owner.Center).SafeNormalize(Vector2.UnitX).ToRotation()
				: -MathHelper.PiOver2;
			_baseAngleReady = true;
		}

		public override void AI()
		{
			int index = (int)Projectile.ai[0];
			if (index >= 0 && index < Main.maxNPCs)
			{
				NPC target = Main.npc[index];
				if (target.active && target.life > 0)
					Projectile.Center = target.Center;
			}

			if (Projectile.localAI[0]++ > 0f)
				return;

			for (int i = 0; i < 30; i++)
			{
				Vector2 velocity = Main.rand.NextVector2Circular(7f, 7f);
				Dust dust = Dust.NewDustDirect(Projectile.Center, 1, 1,
					Main.rand.NextBool(2) ? DustID.Shadowflame : DustID.PurpleTorch,
					velocity.X, velocity.Y, 100, default, 1.3f);
				dust.noGravity = true;
			}
		}

		public override bool? CanHitNPC(NPC target) => target.whoAmI == (int)Projectile.ai[0];

		public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
		{
			target.AddBuff(ModContent.BuffType<ArmorCrush>(), RotfangDaggerPlayer.ArmorCrushDuration);
			target.AddBuff(ModContent.BuffType<DeepWound>(), RotfangDaggerPlayer.DeepWoundDuration);

			// 处决命中后给玩家一股沿闪现方向的惯性
			Player owner = Main.player[Projectile.owner];
			if (owner.active && !owner.dead)
			{
				float inertiaDir = owner.Center.X >= target.Center.X ? 1f : -1f;
				owner.GetModPlayer<RotfangDaggerPlayer>().ApplyExecutionInertia(inertiaDir);
			}

			bool killed = target.life <= 0;
			bool client = !Main.dedServ;

			if (killed)
			{
				// 处决击杀：紫色血液爆溅 + 地面紫色血泊
				SpawnPurpleBloodBurst(target);

				if (client)
				{
					Vector2 poolCenter = target.Bottom;
					if (GroundSnapper.TryFindGroundBelow(target.Center, 40, out Vector2 ground))
						poolCenter = new Vector2(target.Center.X, ground.Y);

					Projectile.NewProjectile(Projectile.GetSource_FromThis(), poolCenter, Vector2.Zero,
						ModContent.ProjectileType<RotfangBloodPoolFx>(), 0, 0f, Projectile.owner);
				}
			}

			// 只有真正击杀时才碎屏（非致命处决只保留斩击表现）
			if (killed && RotfangDaggerPlayer.ExecuteScreenShatter && client)
			{
				ScreenShatterSystem.CreateAtFocal(target.Center - Main.screenPosition,
					sliceUpdatesPerFrame: 1,
					slowDurationFrames: 18);
			}

			if (Main.dedServ)
				return;

			for (int i = 0; i < 8; i++)
			{
				Vector2 velocity = Main.rand.NextVector2Circular(4.5f, 4.5f);
				Dust dust = Dust.NewDustDirect(target.Center, 1, 1, DustID.PurpleTorch,
					velocity.X, velocity.Y, 100, default, 1.2f);
				dust.noGravity = true;
			}
		}

		/// <summary>处决击杀时从敌人身上爆开的紫色血液。</summary>
		private static void SpawnPurpleBloodBurst(NPC target)
		{
			if (Main.dedServ)
				return;

			Vector2 center = target.Center;

			for (int i = 0; i < 44; i++)
			{
				Vector2 velocity = Main.rand.NextVector2Circular(2.2f, 8.8f);
				velocity.Y -= Main.rand.NextFloat(0.4f, 3.8f);
				Dust dust = Dust.NewDustDirect(center, 1, 1, DustID.PurpleTorch,
					velocity.X, velocity.Y, 100, default, Main.rand.NextFloat(1.1f, 1.8f));
				dust.noGravity = true;
			}

			for (int i = 0; i < 16; i++)
			{
				Vector2 velocity = Main.rand.NextVector2Circular(1.5f, 6.5f);
				velocity.Y -= Main.rand.NextFloat(0.4f, 3.2f);
				Dust dust = Dust.NewDustDirect(center, 1, 1, DustID.Shadowflame,
					velocity.X, velocity.Y, 100, default, Main.rand.NextFloat(1.1f, 1.6f));
				dust.noGravity = true;
			}
		}

		public override bool PreDraw(ref Color lightColor)
		{
			Effect effect = LuxShader.BloodSlashTrail ?? LuxShader.RingTrail;
			if (effect is null || effect.IsDisposed)
				return false;

			float life = Projectile.timeLeft / (float)Life; // 1 → 0
			float fade = MathHelper.Clamp(life * 1.6f, 0f, 1f);
			float sweep = MathHelper.Lerp(0.45f, 1f, 1f - life);

			Vector2 center = Projectile.Center;
			float baseAngle = _baseAngle;
			if (!_baseAngleReady)
			{
				Player owner = Main.player[Projectile.owner];
				baseAngle = owner.active
					? (center - owner.Center).SafeNormalize(Vector2.UnitX).ToRotation()
					: -MathHelper.PiOver2;
			}

			const int count = 15;
			List<Vector2> points = new(count);
			for (int i = 0; i < count; i++)
			{
				float p = i / (float)(count - 1);
				float angle = baseAngle + MathHelper.Lerp(-1.4f, 1.4f, p) * sweep;
				float radius = ArcRadius * (0.88f + 0.12f * MathF.Sin(p * MathHelper.Pi));
				points.Add(center + angle.ToRotationVector2() * radius);
			}

			TrailSmoothing.Resample(points, _smoothPoints, 64, 2f);
			if (_smoothPoints.Count <= 2)
				return false;

			Texture2D noise = TextureCache.Get("Luxcinder/Assets/Textures/SoftNoise");

			var trail = new LuxPrimitiveTrail(
				completion =>
				{
					float width = MathHelper.Lerp(2f, 16f, completion) * fade;
					return width * (1f - TrailSmoothing.HeadEase(0.9f, completion) * 0.6f);
				},
				completion =>
				{
					Color color = Color.Lerp(new Color(70, 0, 40), new Color(220, 80, 170), completion);
					color.A = (byte)(255 * fade * MathF.Pow(completion, 0.8f));
					return color;
				},
				effect, 40, false);

			SpriteBatch sb = Main.spriteBatch;
			sb.End();
			trail.Draw(_smoothPoints, -Main.screenPosition, noise, (float)Main.GlobalTimeWrappedHourly);
			sb.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, Main.DefaultSamplerState,
				DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);

			return false;
		}
	}
}
