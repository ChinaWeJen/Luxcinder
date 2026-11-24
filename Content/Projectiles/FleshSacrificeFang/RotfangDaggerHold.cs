using Luxcinder.Assets.Register;
using Luxcinder.Common.Graphics;
using Luxcinder.Common.Graphics.Vfx;
using Luxcinder.Content.Items.BOSS_Booty.FleshSacrificeFang;
using Luxcinder.Content.Players;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Projectiles.FleshSacrificeFang
{
	/// <summary>
	/// 腐牙匕首的「藏势」手持弹幕：只负责把刀画在手上、按蓄力层数加光，不造成伤害。
	/// 状态由 <see cref="RotfangDaggerPlayer"/> 管理，藏势结束时自动消失。
	/// </summary>
	public sealed class RotfangDaggerHold : ModProjectile
	{
		public override string Texture =>
			"Luxcinder/Content/Items/BOSS_Booty/FleshSacrificeFang/RotfangDagger";

		// 贴图坐标系：刀柄（握点）与刀尖，用于把刀身对齐到瞄准方向
		// 24×28 贴图，原点 = 中心 (12,14)，握点在原点 + (9,-10) = (21,4)
		private static readonly Vector2 Hilt = new(21f, 4f);
		private static readonly Vector2 Tip = new(1f, 26f);

		private Player Owner => Main.player[Projectile.owner];

		// shader 用的 1×1 白像素（**不要**用 TextureAssets.MagicPixel：这版游戏里它是 1×1000，
		// 拉伸绘制时会甩出整屏放射长条）
		private static Texture2D _whitePixel;

		public override void Unload()
		{
			_whitePixel = null;
		}

		public override void SetStaticDefaults()
		{
			ProjectileID.Sets.HeldProjDoesNotUsePlayerGfxOffY[Type] = true;
		}

		public override void SetDefaults()
		{
			Projectile.width = 4;
			Projectile.height = 4;
			Projectile.aiStyle = -1;
			Projectile.friendly = false;
			Projectile.hostile = false;
			Projectile.penetrate = -1;
			Projectile.tileCollide = false;
			Projectile.ignoreWater = true;
			Projectile.timeLeft = 2;
			Projectile.scale = 1f;
		}

		public override bool ShouldUpdatePosition() => false;

		public override void AI()
		{
			Player player = Owner;
			var bp = player.GetModPlayer<RotfangDaggerPlayer>();
			if (!player.active || player.dead || !bp.Concealed)
			{
				Projectile.Kill();
				return;
			}

			Projectile.timeLeft = 2;
			player.heldProj = Projectile.whoAmI;
			player.itemAnimation = 2;
			player.itemTime = 2;

			Vector2 fallback = new(player.direction == 0 ? 1f : player.direction, 0f);
			Vector2 aim = (Main.MouseWorld - player.MountedCenter).SafeNormalize(fallback);
			float aimAngle = aim.ToRotation();

			float armRotation = aimAngle - MathHelper.PiOver2 + 0.35f * (aim.X >= 0f ? 1f : -1f);
			player.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, armRotation);
			player.ChangeDir(aim.X >= 0f ? 1 : -1);

			Vector2 hand = player.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, armRotation);
			hand.Y += player.gfxOffY;

			Projectile.Center = hand + aim * 3f;
			Projectile.rotation = aimAngle;
			Projectile.spriteDirection = aim.X >= 0f ? 1 : -1;

			if (Main.rand.NextBool(3))
			{
				float charge = bp.ChargeLayers / (float)RotfangDaggerPlayer.MaxLayers;
				Vector2 spawn = hand + Main.rand.NextVector2Circular(14f, 14f);
				Vector2 velocity = (hand - spawn).SafeNormalize(Vector2.Zero) * Main.rand.NextFloat(0.4f, 1.4f);
				Dust dust = Dust.NewDustDirect(spawn, 1, 1, DustID.PurpleTorch,
					velocity.X, velocity.Y, 100, default, 0.8f + 0.5f * charge);
				dust.noGravity = true;
			}
		}

		public override bool PreDraw(ref Color lightColor)
		{
			Player player = Owner;
			if (!player.active || player.dead)
				return false;

			Texture2D texture = TextureAssets.Item[ModContent.ItemType<RotfangDagger>()].Value;
			if (texture is null || texture.IsDisposed)
				return false;

			var bp = player.GetModPlayer<RotfangDaggerPlayer>();
			float charge = bp.ChargeLayers / (float)RotfangDaggerPlayer.MaxLayers;

			Vector2 fallback = new(player.direction == 0 ? 1f : player.direction, 0f);
			Vector2 aim = (Main.MouseWorld - player.MountedCenter).SafeNormalize(fallback);
			float aimAngle = aim.ToRotation();
			bool flip = aim.X < 0f;

			float bodyAngle = (Tip - Hilt).ToRotation();
			float rot = flip ? aimAngle - (MathHelper.Pi - bodyAngle) : aimAngle - bodyAngle;
			SpriteEffects effects = flip ? SpriteEffects.FlipHorizontally : SpriteEffects.None;

			Vector2 drawPos = Projectile.Center - Main.screenPosition;
			SpriteBatch sb = Main.spriteBatch;
			Matrix view = Main.GameViewMatrix.TransformationMatrix;

			// 光晕 / 蓄力环：加法批次（SoftBloomCircleAdditive 是预乘贴图，AlphaBlend 下会发灰）
			sb.End();
			sb.Begin(SpriteSortMode.Immediate, BlendState.Additive, Main.DefaultSamplerState,
				DepthStencilState.None, RasterizerState.CullNone, null, view);

			Texture2D glow = ProceduralNoises.SoftBloomCircleAdditive;
			if (glow is not null && !glow.IsDisposed)
			{
				Vector2 glowCenter = drawPos + aim * 11f;
				Color glowColor = new Color(150, 80, 255) * (0.20f + 0.45f * charge);
				sb.Draw(glow, glowCenter, null, glowColor, 0f, glow.Size() * 0.5f,
					0.10f + 0.07f * charge, SpriteEffects.None, 0f);
			}

			// 蓄力环：专属 shader（成长中的「<」），不再用 MagicPixel 拼圆
			if (bp.ChargeLayers > 0)
				TryDrawChargeShader(player, bp, sb, view, aimAngle);

			sb.End();
			sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
				DepthStencilState.None, RasterizerState.CullNone, null, view);

			Color body = Color.Lerp(lightColor, Color.White, 0.3f);
			// 翻转时 origin.X 必须镜像回来（XOR），否则左手边刀会被顶掉 (W - 2*HiltX) 像素
			Vector2 origin = flip ? new Vector2(texture.Width - Hilt.X, Hilt.Y) : Hilt;
			Main.EntitySpriteDraw(texture, drawPos, null,
				new Color(140, 60, 255) * (0.25f + 0.5f * charge),
				rot, origin, Projectile.scale * 1.12f, effects, 0);
			Main.EntitySpriteDraw(texture, drawPos, null, body,
				rot, origin, Projectile.scale, effects, 0);

			return false;
		}

		/// <summary>
		/// 五圈蓄力符文环（RotfangCharge.fx）：极坐标在像素着色器里算，宽度按像素矫正，
		/// 不再依赖 1×1 像素拼圆（那套在这版游戏的 MagicPixel(1×1000) 上会甩出整屏长条）。
		/// </summary>
		private static bool TryDrawChargeShader(Player player, RotfangDaggerPlayer bp,
			SpriteBatch sb, Matrix view, float aimAngle)
		{
			Effect effect = LuxShader.RotfangCharge;
			Texture2D noise = LuxNoiseTextures.Soft;
			if (effect is null || effect.IsDisposed || noise is null || noise.IsDisposed)
				return false;

			if (_whitePixel is null || _whitePixel.IsDisposed)
			{
				_whitePixel = new Texture2D(Main.instance.GraphicsDevice, 1, 1);
				_whitePixel.SetData(new[] { Color.White });
			}

			const float sizePx = 190f;
			float progress = bp.ChargeLayers / (float)RotfangDaggerPlayer.MaxLayers;

			Vector2 drawPos = player.MountedCenter - Main.screenPosition;
			Vector2 worldSize = new Vector2(sizePx) * Main.GameViewMatrix.Zoom;

			Matrix projection = Matrix.CreateOrthographicOffCenter(
				0f,
				Main.instance.GraphicsDevice.Viewport.Width,
				Main.instance.GraphicsDevice.Viewport.Height,
				0f,
				0f,
				1f);

			Vector3 primary = new Color(96, 32, 150).ToVector3();
			Vector3 secondary = new Color(226, 150, 255).ToVector3();

			if (!VfxMaterials.TryConfigureSpriteField(
					effect,
					new SpriteFieldMaterial(progress, worldSize, primary, secondary),
					view * projection,
					Main.GlobalTimeWrappedHourly))
				return false;

			effect.CurrentTechnique.Passes[0].Apply();
			Main.instance.GraphicsDevice.Textures[1] = noise;
			Main.instance.GraphicsDevice.SamplerStates[1] = SamplerState.LinearWrap;

			sb.Draw(_whitePixel, drawPos, null, Color.White, aimAngle, new Vector2(0.5f),
				new Vector2(sizePx), SpriteEffects.None, 0f);
			return true;
		}
	}
}
