using System;
using System.Collections.Generic;
using Luxcinder.Content.Effects;
using Luxcinder.Content.Buffs;
using Luxcinder.Content.Items.QuenchedSeries;
using Luxcinder.Content.Players;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Projectiles.QuenchedSeries
{
	/// <summary>
	/// 纵火者 · 抛弓回旋镖（2026-12-13）：
	/// 去程直线穿透、回程自动飞回手里；对燃烧中的敌人伤害 ×1.6 并在脚下爆出大火场。
	/// 飞过火场时会「引燃」自己，贴图边缘荧光更亮并附加纵火灼烧。
	/// <para>去程 / 回程各命中同一敌人一次（每段各一份命中表）。</para>
	/// </summary>
	public sealed class ArsonistBoomerang : ModProjectile
	{
		private const int Life = 90;
		private const int OutboundFrames = 34;
		private const float BowScale = 0.95f;

		private readonly HashSet<int> _hitOutbound = new();
		private readonly HashSet<int> _hitReturn = new();
		private bool _ignited;
		private bool _returning;
		private int _age;

		private float SpinDirection => Projectile.ai[1] >= 0f ? 1f : -1f;

		public override string Texture => "Luxcinder/Content/Items/QuenchedSeries/Arsonist";

		public override void SetDefaults()
		{
			Projectile.width = 24;
			Projectile.height = 24;
			Projectile.aiStyle = -1;
			Projectile.friendly = true;
			Projectile.hostile = false;
			Projectile.penetrate = -1;
			Projectile.tileCollide = false;
			Projectile.ignoreWater = true;
			Projectile.timeLeft = Life;
			Projectile.DamageType = DamageClass.Ranged;
			Projectile.usesLocalNPCImmunity = true;
			Projectile.localNPCHitCooldown = 1;
			Projectile.knockBack = 6f;
		}

		public override void OnSpawn(Terraria.DataStructures.IEntitySource source)
		{
			// 旋转方向在生成时定死，回程反向时不会突然倒转
			Projectile.ai[1] = Projectile.velocity.X >= 0f ? 1f : -1f;
			_age = 0;
			_returning = false;
			_hitOutbound.Clear();
			_hitReturn.Clear();
		}

		public override void Unload()
		{
		}

		public override void AI()
		{
			Player player = Main.player[Projectile.owner];
			if (!player.active || player.dead)
			{
				Projectile.Kill();
				return;
			}

			Projectile.rotation += 0.42f * SpinDirection;

			_age++;
			int elapsed = _age;
			_returning = elapsed >= OutboundFrames;
			if (_returning)
			{
				// 回程必定回手：每帧把 timeLeft 续住，不再靠总寿命 90 帧半路超时自灭
				Projectile.timeLeft = 60;

				Vector2 toOwner = player.MountedCenter - Projectile.Center;
				float distance = toOwner.Length();
				if (distance < 30f)
				{
					Projectile.Kill();
					return;
				}

				float returnT = MathHelper.Clamp((elapsed - OutboundFrames) / 24f, 0f, 1f);
				// 离得越远追得越快，跑图/坐骑也追得上
				float catchUp = MathHelper.Clamp((distance - 160f) * 0.12f, 0f, 26f);
				float speed = MathHelper.Lerp(10f, 24f, returnT) + catchUp;
				Projectile.velocity = Vector2.Lerp(Projectile.velocity, toOwner / distance * speed, 0.28f);
			}
			else
			{
				// 去程轻微减速，留出够长的穿透距离
				Projectile.velocity *= 0.985f;
			}

			UpdateIgnited();

			float blink = 0.85f + 0.15f * MathF.Sin(Main.GlobalTimeWrappedHourly * 14f);
			Lighting.AddLight(Projectile.Center,
				(_ignited ? new Vector3(1.0f, 0.72f, 0.30f) : new Vector3(1.0f, 0.42f, 0.10f)) * (0.9f * blink));

			if (Main.rand.NextBool(2))
			{
				Dust dust = Dust.NewDustPerfect(Projectile.Center + Main.rand.NextVector2Circular(8f, 8f),
					Main.rand.NextBool(3) ? DustID.OrangeTorch : DustID.Torch,
					Projectile.velocity * -0.12f + Main.rand.NextVector2Circular(0.8f, 0.8f),
					100, new Color(255, 170, 60), Main.rand.NextFloat(0.9f, 1.5f));
				dust.noGravity = true;
			}
		}

		/// <summary>飞过任意火场时把自己点燃，火尾变白热、命中附加纵火灼烧。</summary>
		private void UpdateIgnited()
		{
			if (_ignited)
				return;

			int patchType = ModContent.ProjectileType<ArsonistFirePatch>();
			for (int i = 0; i < Main.maxProjectiles; i++)
			{
				Projectile patch = Main.projectile[i];
				if (!patch.active || patch.type != patchType)
					continue;

				float reach = patch.width * 0.5f + 28f;
				if (Vector2.DistanceSquared(patch.Center, Projectile.Center) <= reach * reach)
				{
					_ignited = true;
					return;
				}
			}
		}

		/// <summary>去程和回程各能命中同一敌人一次：回程不是摆设，刮到照样掉血/爆燃。</summary>
		public override bool? CanHitNPC(NPC target)
		{
			return _returning
				? !_hitReturn.Contains(target.whoAmI)
				: !_hitOutbound.Contains(target.whoAmI);
		}

		public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
		{
			if (ArsonistBurn.IsBurning(target) || _ignited)
				modifiers.FinalDamage *= 1.6f;
		}

		public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
		{
			if (_returning)
				_hitReturn.Add(target.whoAmI);
			else
				_hitOutbound.Add(target.whoAmI);

			// 爆燃触发条件：敌人先吃到纵火者的灼烧（纵火箭矢/火场挂上的 ArsonistBurn），
			// 再吃到抛弓伤害。普通 OnFire 或第一发抛弓本身都不会触发。
			bool wasBurning = ArsonistBurn.IsBurning(target);
			if (_ignited)
				ArsonistBurn.Apply(target, 360);

			// 对已经被纵火者点着的目标：脚下爆燃（只在 owner 端生成，多人不会重复）
			if (wasBurning && Projectile.owner == Main.myPlayer && ArsonistFirePatch.CanSpawn(Projectile.owner))
			{
				int damage = Math.Max(1, (int)(Projectile.damage * 0.35f));
				Projectile.NewProjectile(Projectile.GetSource_FromThis(), target.Center, Vector2.Zero,
					ModContent.ProjectileType<ArsonistFirePatch>(), damage, 0f, Projectile.owner, 1f);

				ScreenShakeSystem.ShakeAt(target.Center, 2.8f, 460f);
				SoundEngine.PlaySound(SoundID.Item14 with { Volume = 0.45f, Pitch = 0.2f }, target.Center);
			}

			for (int i = 0; i < 6; i++)
			{
				Dust dust = Dust.NewDustDirect(target.position, target.width, target.height,
					DustID.Torch, Main.rand.NextFloat(-3f, 3f), Main.rand.NextFloat(-3f, 3f),
					100, new Color(255, 150, 40), 1.5f);
				dust.noGravity = true;
			}
		}

		public override void OnKill(int timeLeft)
		{
			Player owner = Main.player[Projectile.owner];
			if (owner.active)
				owner.GetModPlayer<ArsonistPlayer>().BowInFlight = false;

			if (Main.dedServ)
				return;

			SoundEngine.PlaySound(SoundID.Item7 with { Volume = 0.6f, Pitch = 0.3f }, Projectile.Center);

			for (int i = 0; i < 12; i++)
			{
				Dust dust = Dust.NewDustPerfect(Projectile.Center + Main.rand.NextVector2Circular(10f, 10f),
					Main.rand.NextBool(3) ? DustID.OrangeTorch : DustID.Torch,
					Main.rand.NextVector2Circular(2.4f, 2.4f), 100,
					new Color(255, 180, 70), Main.rand.NextFloat(1f, 1.8f));
				dust.noGravity = true;
			}
		}

		public override bool PreDraw(ref Color lightColor)
		{
			Texture2D bow = TextureAssets.Item[ModContent.ItemType<Arsonist>()].Value;

			SpriteBatch spriteBatch = Main.spriteBatch;
			Matrix view = Main.GameViewMatrix.TransformationMatrix;
			Vector2 drawPos = Projectile.Center - Main.screenPosition;

			spriteBatch.End();

			if (bow is { IsDisposed: false })
			{
				Vector2 origin = bow.Size() * 0.5f;
				float pulse = 0.85f + 0.15f * MathF.Sin(Main.GlobalTimeWrappedHourly * 10f);
				Color glowColor = _ignited ? new Color(255, 170, 60) : new Color(255, 115, 35);

				// 贴图边缘荧光：把弓贴图沿周围偏移叠一圈（加色），让荧光贴着轮廓边缘发亮，
				// 不再用任何拖尾/实心圆。
				spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.Additive, Main.DefaultSamplerState,
					DepthStencilState.None, Main.Rasterizer, null, view);

				// 内圈亮边（8 方向、偏移 3px）
				for (int i = 0; i < 8; i++)
				{
					float angle = MathF.PI * 2f * i / 8f;
					Vector2 offset = angle.ToRotationVector2() * 3f;
					spriteBatch.Draw(bow, drawPos + offset, null, glowColor * (0.55f * pulse),
						Projectile.rotation, origin, BowScale, SpriteEffects.None, 0f);
				}

				// 外圈柔光（8 方向错开半格、偏移 6px）
				for (int i = 0; i < 8; i++)
				{
					float angle = MathF.PI * 2f * (i + 0.5f) / 8f;
					Vector2 offset = angle.ToRotationVector2() * 6f;
					spriteBatch.Draw(bow, drawPos + offset, null, glowColor * (0.25f * pulse),
						Projectile.rotation, origin, BowScale, SpriteEffects.None, 0f);
				}

				spriteBatch.End();

				// 弓本体
				spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
					DepthStencilState.None, Main.Rasterizer, null, view);
				Color bowColor = _ignited ? new Color(255, 228, 190) : Color.White;
				spriteBatch.Draw(bow, drawPos, null, bowColor, Projectile.rotation,
					origin, BowScale, SpriteEffects.None, 0f);
				spriteBatch.End();
			}

			// 恢复一个 SpriteBatch 批次给后续绘制
			spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
				DepthStencilState.None, Main.Rasterizer, null, view);

			return false;
		}
	}
}
