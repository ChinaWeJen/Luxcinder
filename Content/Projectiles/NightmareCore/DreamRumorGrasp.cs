using System;
using Luxcinder.Assets.Register;
using Luxcinder.Common.Graphics.Vfx;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Projectiles.NightmareCore
{
	/// <summary>
	/// 困梦谣言召唤出的「恍惚之握」头（2026-11-23，改成星尘龙式链式弹幕）。
	/// <para>
	/// 移动逻辑照原版星尘龙的 aiStyle 121：有敌人就朝最近敌人加速扑（越近加速度越大、
	/// 速度上限 30），没敌人就贴着主人飘（上限 15）；每帧把自己的位置/朝向写进去，
	/// 体节与尾巴各自跟着上一节。链节间距离照 Boss 的握：头→首节 43、体节之间 17。
	/// </para>
	/// <para><b>只有头部造成伤害</b>：体节/尾 <c>friendly = false</c>、且 <c>CanDamage</c> 恒 false。</para>
	/// </summary>
	public sealed class DreamRumorGrasp : ModProjectile
	{
		public const int BodyCount = 5;

		private const int Life = 420;

		/// <summary>每帧体型成长量（原版 0.01，最高 1.5 倍）。我们的握头贴图偏大，默认不长大。</summary>
		private const float GrowthPerTick = 0f;
		private const float MaxGrowth = 1.5f;
		private const float BaseScale = 1f;

		public override string Texture =>
			"Luxcinder/Content/NPCs/Bosses/NightmaresNucleus/LinkedEntities/DazedGrasp/NucleusDazedGrasp";

		public override void SetDefaults()
		{
			Projectile.width = 70;
			Projectile.height = 52;
			Projectile.aiStyle = -1;
			Projectile.friendly = true;              // 只有头打人
			Projectile.hostile = false;
			Projectile.DamageType = DamageClass.Magic;
			Projectile.penetrate = -1;
			Projectile.tileCollide = false;
			Projectile.ignoreWater = true;
			Projectile.timeLeft = Life;
			Projectile.netImportant = true;
			Projectile.usesLocalNPCImmunity = true;
			Projectile.localNPCHitCooldown = 22;
			Projectile.Opacity = 0f;
		}

		public override void AI()
		{
			Player player = Main.player[Projectile.owner];
			if (!player.active || player.dead)
			{
				Projectile.Kill();
				return;
			}

			if (Projectile.localAI[0] == 0f)
			{
				Projectile.localAI[0] = 1f;
				SpawnChain();
			}

			Projectile.Opacity = MathHelper.Min(1f, Projectile.Opacity + 0.07f);

			// ---- 头部移动：逐字照 Projectile.AI_121_StardustDragon 的 625 分支 ----
			Vector2 playerCenter = player.Center;
			const float targetRange = 700f;      // num4
			const float playerRange = 1000f;     // num5
			int targetIndex = -1;

			if (Vector2.Distance(Projectile.Center, playerCenter) > 2000f)
				Projectile.Center = playerCenter;

			int minionTarget = player.MinionAttackTargetNPC;
			if (minionTarget >= 0 && minionTarget < Main.maxNPCs)
			{
				NPC fixedTarget = Main.npc[minionTarget];
				if (fixedTarget.CanBeChasedBy(Projectile)
					&& Vector2.Distance(Projectile.Center, fixedTarget.Center) < targetRange * 2f)
					targetIndex = minionTarget;
			}

			if (targetIndex < 0)
			{
				for (int i = 0; i < Main.maxNPCs; i++)
				{
					NPC npc = Main.npc[i];
					if (!npc.CanBeChasedBy(Projectile))
						continue;
					if (Vector2.Distance(playerCenter, npc.Center) >= playerRange)
						continue;
					if (Vector2.Distance(Projectile.Center, npc.Center) < targetRange)
						targetIndex = i;
				}
			}

			if (targetIndex >= 0)
			{
				NPC npc = Main.npc[targetIndex];
				Vector2 toTarget = npc.Center - Projectile.Center;
				float accel = toTarget.Length() < 600f ? 0.6f : 0.4f;
				if (toTarget.Length() < 300f)
					accel = 0.8f;

				if (toTarget.Length() > npc.Size.Length() * 0.75f)
				{
					Projectile.velocity += Vector2.Normalize(toTarget) * accel * 1.5f;
					if (Vector2.Dot(Projectile.velocity, toTarget) < 0.25f)
						Projectile.velocity *= 0.8f;
				}

				if (Projectile.velocity.Length() > 30f)
					Projectile.velocity = Vector2.Normalize(Projectile.velocity) * 30f;
			}
			else
			{
				float accel = 0.2f;
				Vector2 toPlayer = playerCenter - Projectile.Center;
				float playerDistance = toPlayer.Length();
				if (playerDistance < 200f)
					accel = 0.12f;
				if (playerDistance < 140f)
					accel = 0.06f;

				if (playerDistance > 100f)
				{
					if (Math.Abs(playerCenter.X - Projectile.Center.X) > 20f)
						Projectile.velocity.X += accel * Math.Sign(playerCenter.X - Projectile.Center.X);
					if (Math.Abs(playerCenter.Y - Projectile.Center.Y) > 10f)
						Projectile.velocity.Y += accel * Math.Sign(playerCenter.Y - Projectile.Center.Y);
				}
				else if (Projectile.velocity.Length() > 2f)
				{
					Projectile.velocity *= 0.96f;
				}

				if (Math.Abs(Projectile.velocity.Y) < 1f)
					Projectile.velocity.Y -= 0.1f;

				if (Projectile.velocity.Length() > 15f)
					Projectile.velocity = Vector2.Normalize(Projectile.velocity) * 15f;
			}

			// 体型随年龄长大（vanilla：clamp(localAI[0],0,50)，scale = 1 + age*0.01）
			// 体型成长：原版 `scale = 1 + age*0.01`（最高 1.5）是给 30px 的小龙头用的，
			// 我们的握头贴图 92×70，1.5 倍直接爆屏 —— 所以每帧成长量默认 0（固定 1 倍）。
			// 想恢复成长就把 GrowthPerTick 改成 0.01f。
			Projectile.localAI[0] = MathHelper.Min(Projectile.localAI[0] + 1f, 50f);
			Projectile.scale = MathHelper.Min(BaseScale + Projectile.localAI[0] * GrowthPerTick, MaxGrowth);

			// 头部朝向：照星尘龙那样贴速度方向转，但贴图本身朝右，
			// 所以只做「朝左翻面 + 角度减 π」的镜像式旋转，永远不会头下脚上。
			float speed2 = Projectile.velocity.LengthSquared();
			if (speed2 > 0.04f)
			{
				float targetFacing = Projectile.velocity.ToRotation();
				float current = Projectile.localAI[1];
				Projectile.localAI[1] = current + MathHelper.WrapAngle(targetFacing - current) * 0.22f;
			}

			float facing = Projectile.localAI[1];

			// 照 Boss 的 NucleusDazedGrasp.UpdateOrientation：
			// 用 0.15 的滞回决定"翻面"，再配合垂直镜像，视觉上是纯旋转、不会在正上/正下附近抽搐
			if (Projectile.spriteDirection == 0)
				Projectile.spriteDirection = 1;

			float dirX = MathF.Cos(facing);
			if (Projectile.spriteDirection == -1)
			{
				if (dirX >= 0.15f)
					Projectile.spriteDirection = 1;
			}
			else if (dirX <= -0.15f)
			{
				Projectile.spriteDirection = -1;
			}

			if (Projectile.timeLeft < 40)
				Projectile.Opacity = MathHelper.Clamp(Projectile.timeLeft / 40f, 0f, 1f);

			if (!Main.dedServ && Main.rand.NextBool(3))
			{
				Dust dust = Dust.NewDustDirect(Projectile.Center + Main.rand.NextVector2Circular(26f, 18f), 1, 1,
					Main.rand.NextBool(2) ? DustID.Shadowflame : DustID.PurpleTorch,
					-Projectile.velocity.X * 0.1f, -Projectile.velocity.Y * 0.1f, 100, default, 1.1f);
				dust.noGravity = true;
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
			Texture2D head = ModContent.Request<Texture2D>(Texture, ReLogic.Content.AssetRequestMode.ImmediateLoad).Value;
			if (head is null || head.IsDisposed)
				return false;

			Texture2D glow = ProceduralNoises.SoftBloomCircleAdditive;
			Vector2 center = Projectile.Center - Main.screenPosition;

			// 与 UpdateOrientation 配套：翻面时旋转角 +π、翻两个轴；不翻面时只做垂直镜像
			// （组合起来等价于"贴图沿朝向纯旋转"，所以转身是连续的，不会折）
			bool mirrored = Projectile.spriteDirection == -1;
			float facing = Projectile.localAI[1];
			float rotation = mirrored ? facing : facing + MathHelper.Pi;
			SpriteEffects effects = mirrored
				? SpriteEffects.FlipVertically
				: SpriteEffects.FlipHorizontally | SpriteEffects.FlipVertically;
			Vector2 origin = head.Size() * 0.5f;

			SpriteBatch sb = Main.spriteBatch;
			sb.End();
			sb.Begin(SpriteSortMode.Immediate, BlendState.Additive, Main.DefaultSamplerState,
				DepthStencilState.None, RasterizerState.CullNone, null,
				Main.GameViewMatrix.TransformationMatrix);

			if (glow is not null && !glow.IsDisposed)
			{
				sb.Draw(glow, center, null, new Color(120, 40, 200) * (0.45f * Projectile.Opacity), 0f,
					glow.Size() * 0.5f, new Vector2(0.22f, 0.16f), SpriteEffects.None, 0f);
			}

			sb.End();
			sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
				DepthStencilState.None, RasterizerState.CullNone, null,
				Main.GameViewMatrix.TransformationMatrix);

			Color light = Lighting.GetColor((int)(Projectile.Center.X / 16f), (int)(Projectile.Center.Y / 16f));
			float headScale = Projectile.scale;
			Main.EntitySpriteDraw(head, center, null,
				new Color(150, 40, 220) * (0.35f * Projectile.Opacity), rotation, origin, headScale * 1.06f, effects, 0f);
			Main.EntitySpriteDraw(head, center, null,
				Color.Lerp(light, Color.White, 0.15f) * Projectile.Opacity, rotation, origin, headScale, effects, 0f);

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
			Projectile.friendly = false;     // 只有头打人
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
			Texture2D texture = ModContent.Request<Texture2D>(Texture, ReLogic.Content.AssetRequestMode.ImmediateLoad).Value;
			if (texture is null || texture.IsDisposed)
				return false;

			DreamRumorGraspChain.DrawSegment(texture, Projectile, new Color(150, 40, 220), 1f);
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
			Texture2D texture = ModContent.Request<Texture2D>(Texture, ReLogic.Content.AssetRequestMode.ImmediateLoad).Value;
			if (texture is null || texture.IsDisposed)
				return false;

			DreamRumorGraspChain.DrawSegment(texture, Projectile, new Color(140, 36, 210), 0.85f);
			return false;
		}
	}

	/// <summary>链式跟随：照原版星尘龙的体节分支（贴上一节后方 16*scale、朝向差 10% 平滑）。</summary>
	internal static class DreamRumorGraspChain
	{
		/// <summary>原版 num17：节间距 = 16 * 上一节的 scale。</summary>
		private const float LinkLength = 16f;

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
			float spacing = LinkLength * parentScale;

			Vector2 link = parent.Center - segment.Center;

			// 原版：与父节朝向有差时，把连线本身转 10%（链子转弯更柔和）
			if (parent.rotation != segment.rotation)
				link = link.RotatedBy(MathHelper.WrapAngle(parent.rotation - segment.rotation) * 0.1f);

			if (link != Vector2.Zero)
				segment.Center = parent.Center - Vector2.Normalize(link) * spacing;

			// 我们贴图的长轴是 X（Boss 那套约定），所以不加原版的 +Pi/2
			segment.rotation = link.ToRotation();
			segment.scale = parentScale;
			segment.spriteDirection = link.X > 0f ? 1 : -1;
			segment.Opacity = parent.Opacity;
			segment.velocity = Vector2.Zero;
		}

		public static void DrawSegment(Texture2D texture, Projectile segment, Color glowColor, float glowScale)
		{
			Vector2 pos = segment.Center - Main.screenPosition;
			Vector2 origin = texture.Size() * 0.5f;
			Color light = Lighting.GetColor((int)(segment.Center.X / 16f), (int)(segment.Center.Y / 16f));
			Color body = Color.Lerp(light, Color.White, 0.15f) * segment.Opacity;
			float scale = glowScale * segment.scale;

			Main.EntitySpriteDraw(texture, pos, null, glowColor * (0.30f * segment.Opacity),
				segment.rotation, origin, scale * 1.08f, SpriteEffects.None, 0f);
			Main.EntitySpriteDraw(texture, pos, null, body,
				segment.rotation, origin, scale, SpriteEffects.None, 0f);
		}
	}
}
