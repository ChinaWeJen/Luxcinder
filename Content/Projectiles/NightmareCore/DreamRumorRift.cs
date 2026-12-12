using System;
using Luxcinder.Assets.Register;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Projectiles.NightmareCore
{
	/// <summary>
	/// 困梦谣言的「裂缝」（2026-11-23）：纯视觉弹幕，不开伤害。张开 → 逐枚吐出追踪梦呓 → 闭合。
	/// <para>ai[0] = 朝外方向角；ai[1] ≥ 1 表示这条裂缝会拖出一只恍惚之握。</para>
	/// </summary>
	public sealed class DreamRumorRift : ModProjectile
	{
		public const int BoltsPerRift = 3;

		private const int OpenFrames = 16;
		private const int FirstBoltAge = 24;
		private const int BoltInterval = 12;
		private const int LifeFrames = 84;
		private const float CrackLength = 76f;

		// 没有贴图，全部程序化绘制；这里只是给 tML 一个合法路径
		public override string Texture => "Terraria/Images/Projectile_1";

		public override void SetDefaults()
		{
			Projectile.width = 32;
			Projectile.height = 64;
			Projectile.aiStyle = -1;
			Projectile.friendly = false;   // 本体不开伤害，伤害由梦呓结算
			Projectile.hostile = false;
			Projectile.penetrate = -1;
			Projectile.tileCollide = false;
			Projectile.ignoreWater = true;
			Projectile.timeLeft = LifeFrames;
		}

		public override bool ShouldUpdatePosition() => false;

		public override bool? CanDamage() => false;

		public override void AI()
		{
			Projectile.velocity = Vector2.Zero;

			if (Projectile.localAI[0] == 0f)
			{
				Projectile.localAI[0] = 1f;

				if (!Main.dedServ && Projectile.owner == Main.myPlayer)
					SoundEngine.PlaySound(SoundID.Item103 with { Volume = 0.45f, Pitch = 0.15f }, Projectile.Center);

				if (Projectile.ai[1] >= 0.5f && Projectile.owner == Main.myPlayer && !AnyGraspAlive(Projectile.owner))
					Projectile.NewProjectile(Projectile.GetSource_FromThis(), Projectile.Center, Vector2.Zero,
						ModContent.ProjectileType<DreamRumorGrasp>(), Projectile.damage, Projectile.knockBack,
						Projectile.owner);
			}

			int age = (int)++Projectile.localAI[1];
			int boltIndex = age - FirstBoltAge;
			if (boltIndex >= 0 && boltIndex % BoltInterval == 0 && boltIndex / BoltInterval < BoltsPerRift
				&& Projectile.owner == Main.myPlayer)
				FireBolt(boltIndex / BoltInterval);

			if (!Main.dedServ && age < LifeFrames - 20 && Main.rand.NextBool(2))
			{
				Vector2 offset = Main.rand.NextVector2Circular(10f, 28f);
				Dust dust = Dust.NewDustDirect(Projectile.Center + offset, 1, 1, DustID.PurpleTorch,
					-Main.rand.NextFloat(0.4f, 1.6f), -Main.rand.NextFloat(0.4f, 1.6f), 100, default, 0.95f);
				dust.noGravity = true;
			}
		}

		/// <summary>同一玩家同时只允许存在一只恍惚之握（自动连发时别叠出第二只来）。</summary>
		private static bool AnyGraspAlive(int owner)
		{
			int graspType = ModContent.ProjectileType<DreamRumorGrasp>();
			for (int i = 0; i < Main.maxProjectiles; i++)
			{
				Projectile other = Main.projectile[i];
				if (other.active && other.type == graspType && other.owner == owner)
					return true;
			}

			return false;
		}

		private void FireBolt(int index)
		{
			float t = BoltsPerRift <= 1 ? 0f : index / (float)(BoltsPerRift - 1);
			float spread = MathHelper.Lerp(-0.42f, 0.42f, t);
			Vector2 direction = (Projectile.ai[0] + spread).ToRotationVector2();

			Projectile.NewProjectile(Projectile.GetSource_FromThis(), Projectile.Center, direction * 7.5f,
				ModContent.ProjectileType<DreamRumorBolt>(), Projectile.damage, Projectile.knockBack, Projectile.owner);

			if (!Main.dedServ)
				SoundEngine.PlaySound(SoundID.Item9 with { Volume = 0.35f, Pitch = 0.3f + t * 0.2f }, Projectile.Center);
		}

		public override bool PreDraw(ref Color lightColor)
		{
			int age = (int)Projectile.localAI[1];
			float open = MathHelper.Clamp(age / (float)OpenFrames, 0f, 1f);
			float close = MathHelper.Clamp((LifeFrames - age) / 14f, 0f, 1f);
			float reveal = MathHelper.Min(open, close);
			if (reveal <= 0.01f)
				return false;

			Texture2D pixel = TextureAssets.MagicPixel.Value;
			if (pixel is null || pixel.IsDisposed)
				return false;

			float pulse = 0.85f + 0.15f * MathF.Sin(Main.GlobalTimeWrappedHourly * 11f + Projectile.identity);
			float alpha = reveal * pulse;
			float length = CrackLength * MathHelper.SmoothStep(0f, 1f, reveal);

			float axisAngle = Projectile.ai[0] + MathHelper.PiOver2; // 裂缝长轴切向
			Vector2 axis = axisAngle.ToRotationVector2();
			Vector2 normal = (axisAngle - MathHelper.PiOver2).ToRotationVector2();
			Vector2 screenCenter = Projectile.Center - Main.screenPosition;

			SpriteBatch sb = Main.spriteBatch;
			sb.End();
			sb.Begin(SpriteSortMode.Immediate, BlendState.Additive, Main.DefaultSamplerState,
				DepthStencilState.None, RasterizerState.CullNone, null,
				Main.GameViewMatrix.TransformationMatrix);

			// 外晕：拉长的紫色椭圆
			Texture2D glow = ProceduralNoises.SoftBloomCircleAdditive;
			if (glow is not null && !glow.IsDisposed)
			{
				sb.Draw(glow, screenCenter, null, new Color(110, 40, 200) * (0.32f * alpha),
					axisAngle, glow.Size() * 0.5f, new Vector2(0.10f + 0.05f * reveal, 0.22f + 0.10f * reveal),
					SpriteEffects.None, 0f);
			}

			// 裂缝：沿长轴分 10 段，法向随机抖动；先画宽的紫焰，再叠白热芯
			const int segments = 10;
			Vector2 previous = screenCenter + axis * (-length * 0.5f);
			for (int i = 1; i <= segments; i++)
			{
				float t = i / (float)segments;
				float across = t - 0.5f;
				float jitter = MathF.Sin(t * 9.4f + Projectile.identity * 0.37f) * 5.5f * (1f - Math.Abs(across) * 1.4f);
				Vector2 point = screenCenter + axis * (across * length) + normal * jitter;

				DrawSegment(sb, pixel, previous, point, new Color(150, 60, 240) * (0.55f * alpha), 6.5f);
				DrawSegment(sb, pixel, previous, point, new Color(255, 235, 255) * (0.85f * alpha), 2.2f);
				previous = point;
			}

			sb.End();
			sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
				DepthStencilState.None, RasterizerState.CullNone, null,
				Main.GameViewMatrix.TransformationMatrix);

			return false;
		}

		private static void DrawSegment(SpriteBatch sb, Texture2D pixel, Vector2 from, Vector2 to, Color color, float thickness)
		{
			Vector2 diff = to - from;
			float length = diff.Length();
			if (length <= 0.5f)
				return;

			sb.Draw(pixel, from, new Rectangle(0, 0, 1, 1), color, diff.ToRotation(), Vector2.Zero,
				new Vector2(length * 1.1f, thickness), SpriteEffects.None, 0f);
		}
	}
}
