using System;
using Luxcinder.Assets.Register;
using Luxcinder.Content.Items.BOSS_Booty.NightmareCore;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Projectiles.MeleeSwing.NightmareContract_Weapon
{
	/// <summary>
	/// 双刀形态的 0.2 秒残影（2026-12-12，DxP）：由 <see cref="NightmareContractPlayer.TrySpawnEcho"/>
	/// 在攻击瞬间生成在玩家 <b>12 tick 前</b> 的位置，原地把这一刀补出来。
	/// <para>残影本体（玩家剪影）由 <c>NightmareEchoAfterimageLayer</c> 复制当前 DrawData 绘制；
	/// 这里只负责挥砍动作、碰撞与刀身。</para>
	/// </summary>
	public sealed class NightmareContractEcho : ModProjectile
	{
		public override string Texture => LuxTexture.InvisAsset.Path;

		/// <summary>残影挥砍时长（帧）。</summary>
		public const int EchoDuration = 18;

		/// <summary>残影伤害倍率。</summary>
		public const float DamageMultiplier = 0.6f;

		private Player Owner => Main.player[Projectile.owner];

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
			Projectile.localNPCHitCooldown = EchoDuration + 2;

			Projectile.timeLeft = EchoDuration;
		}

		public override void OnSpawn(IEntitySource source)
		{
			Projectile.spriteDirection = Projectile.ai[1] >= 0f ? 1 : -1;
			Projectile.rotation = Projectile.ai[0];

			// 出现瞬间的紫雾，保证肉眼能第一时间捕捉到残影
			if (!Main.dedServ)
			{
				for (int i = 0; i < 10; i++)
				{
					Vector2 offset = Main.rand.NextVector2Circular(18f, 30f);
					Vector2 velocity = Main.rand.NextVector2Circular(1.8f, 1.8f);
					Dust dust = Dust.NewDustPerfect(Projectile.Center + offset,
						DustID.Shadowflame, velocity, 120, default, Main.rand.NextFloat(1f, 1.5f));
					dust.noGravity = true;
				}
			}
		}

		/// <summary>残影剩余亮度 0~1（前 45% 保持满亮，之后才淡出）。</summary>
		public float Fade
		{
			get
			{
				float age01 = MathHelper.Clamp(Projectile.localAI[0] / (EchoDuration - 1f), 0f, 1f);
				return 1f - MathHelper.SmoothStep(0.45f, 1f, age01);
			}
		}

		public override void AI()
		{
			float age = Projectile.localAI[0]++;
			if (age >= EchoDuration)
			{
				Projectile.Kill();
				return;
			}

			float t = age / MathF.Max(1f, EchoDuration - 1f);

			NightmareSlashMotion.Sample sample = NightmareSlashMotion.Evaluate(
				t, false, Projectile.ai[0], Projectile.spriteDirection);

			Projectile.rotation = sample.Offset.ToRotation();
			Projectile.scale = sample.Scale;
			Projectile.velocity = Vector2.Zero;
		}

		private Vector2 Tip => Projectile.Center + CurrentSample().Offset;

		private NightmareSlashMotion.Sample CurrentSample()
		{
			float t = Projectile.localAI[0] / MathF.Max(1f, EchoDuration - 1f);
			return NightmareSlashMotion.Evaluate(t, false, Projectile.ai[0], Projectile.spriteDirection);
		}

		public override bool? CanDamage()
		{
			return CurrentSample().Damaging;
		}

		public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
		{
			if (!CurrentSample().Damaging)
				return false;

			float collisionPoint = 0f;
			return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(),
				Projectile.Center, Tip, NightmareSlashMotion.HitWidth * Projectile.scale, ref collisionPoint);
		}

		public override bool PreDraw(ref Color lightColor)
		{
			Player player = Owner;
			if (!player.active || player.dead)
				return false;

			Texture2D texture = TextureAssets.Item[ModContent.ItemType<NightmareContract>()].Value;
			if (texture is null || texture.IsDisposed)
				return false;

			NightmareContractSwing.DrawBlade(texture, Projectile.Center, new Color(160, 140, 230),
				Projectile.rotation, Projectile.scale, Projectile.spriteDirection, 0.9f * Fade);

			return false;
		}
	}
}
