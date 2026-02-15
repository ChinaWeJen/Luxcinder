using System;
using Luxcinder.Common;
using Luxcinder.Content.Dusts;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent.Creative;
using Terraria.GameInput;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.Weapons;
public class DeadStone : ModItem
{
	public override void SetStaticDefaults()
	{
		CreativeItemSacrificesCatalog.Instance.SacrificeCountNeededByItemId[Type] = 1;//旅行模式下研究数目
		ItemID.Sets.GamepadWholeScreenUseRange[Item.type] = true;//手柄状态自由移动
	}

	public override void SetDefaults()
	{
		Item.damage = 1;
		Item.DamageType = UnknownDamageClass.Instance;
		Item.width = 70;
		Item.height = 70;
		Item.useTime = 20;
		Item.useAnimation = 20;
		Item.useStyle = ItemUseStyleID.Shoot;
		Item.knockBack = 5f;
		Item.rare = ItemRarityID.Red;
		Item.UseSound = null;
		Item.shoot = ModContent.ProjectileType<DeadStoneHeldProj>();
		Item.shootSpeed = 2f;

		Item.autoReuse = true;
		Item.channel = true;
		Item.noUseGraphic = true;
		Item.noMelee = true;

		Item.staff[Item.type] = true; // 使其作为法杖使用

		Item.value = Item.buyPrice(gold: 10);
	}
	public override bool CanUseItem(Player player)
	{
		if (player.ownedProjectileCounts[ModContent.ProjectileType<DeadStoneHeldProj>()] == 0)
			return true;
		else
			return false;
	}

	public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position, Vector2 velocity, int type, int damage, float knockback)
	{
		return base.Shoot(player, source, position, velocity, type, damage, knockback);
	}

	public override Color? GetAlpha(Color lightColor)
	{
		return Color.White;//发光
						   //return null;//不发光
	}

	public override void AddRecipes()
	{

	}
}

public class DeadStoneHeldProj : ModProjectile
{
	public override string Texture => "Luxcinder/Common/Empty"; // 使用空贴图

	public override void SetStaticDefaults()
	{

	}

	public override void SetDefaults()
	{
		Projectile.width = 70;
		Projectile.height = 70;

		Projectile.tileCollide = false;
		Projectile.friendly = false;
		Projectile.scale *= 0.6f;
	}

	Player Owner => Main.player[Projectile.owner];

	int count = 0;
	private static bool EnableDisabledVfx = false;

	public override void AI()
	{
		count++;

		//手持弹幕物性
		Owner.itemAnimation = Owner.itemTime = 2;
		Owner.direction = (Main.MouseWorld - Owner.Center).X > 0 ? 1 : -1;
		Projectile.timeLeft = 2;
		Projectile.velocity *= 0.01f;
		Projectile.Center = Owner.Center - (Main.MouseWorld - Owner.Center).SafeNormalize(Vector2.Zero) * 0f;
		Projectile.rotation = (Main.MouseWorld - Owner.Center).ToRotation() + MathHelper.PiOver4;

		if (!Owner.active || Owner.dead || Owner.noItems || Owner.CCed)
		{
			Projectile.Kill();
			return;
		}

		if (!PlayerInput.Triggers.Current.MouseLeft)
		{
			Projectile.Kill();
		}

		//功能
		Vector2 tomouse = (Main.MouseWorld - Owner.Center).SafeNormalize(Vector2.Zero);
		Vector2 projcen = Owner.Center + new Vector2(-3, -3) + tomouse * 30f;

		Lighting.AddLight(projcen, 1.95f, 0.97f, 2.1f);

		// 视觉效果（暂时关闭）：原实现太“花”，先留着代码以便未来调参/重做。
		// 注意：不要用 const false（会触发 CS0162 Unreachable code warning）。
		if (EnableDisabledVfx)
		{
			for (int j = 0; j < 50; j++)
			{
				int num = Dust.NewDust(
					projcen - tomouse.RotatedBy(MathHelper.PiOver2) * 8 + tomouse.RotatedBy(-MathHelper.ToRadians(15f)) * Main.rand.NextFloat(600),
					0,
					0,
					DustID.PurpleTorch,
					0f,
					0f,
					10,
					Color.White,
					1f);
				Main.dust[num].velocity *= 0;
				Main.dust[num].noGravity = true;
			}

			for (int j = 0; j < 50; j++)
			{
				int num = Dust.NewDust(
					projcen + tomouse.RotatedBy(MathHelper.PiOver2) * 8 + tomouse.RotatedBy(MathHelper.ToRadians(15f)) * Main.rand.NextFloat(600),
					0,
					0,
					DustID.CrimsonTorch,
					0f,
					0f,
					10,
					Color.Red,
					1f);
				Main.dust[num].velocity *= 0;
				Main.dust[num].noGravity = true;
			}
		}

		//泰拉瑞亚以正右为0,顺时针为正,正左同时为正负π
		for (int i = 0; i < Main.maxNPCs; i++)
		{
			NPC tar = Main.npc[i];
			Vector2 totar = (Main.npc[i].Center - Owner.Center).SafeNormalize(Vector2.Zero);
			if (Vector2.Distance(Main.npc[i].Center, Owner.Center) < 800
				&& IsAngleInRange(tomouse.ToRotation(), totar.ToRotation(), MathHelper.ToRadians(15f)))
			{
				tar.GetGlobalNPC<LuxGNPC>().Guiding = true;
				tar.GetGlobalNPC<LuxGNPC>().GuidingReset = 2;
				tar.GetGlobalNPC<LuxGNPC>().GuidingNum += 1;
				tar.GetGlobalNPC<LuxGNPC>().guider.Add(Owner.whoAmI);

			}
		}

		base.AI();
	}

	/// <summary>
	/// 角度判定方法
	/// 如果在范围内返回true
	/// </summary>
	/// <param name="angleA"></param>
	/// <param name="angleB"></param>
	/// <param name="x"></param>
	/// <returns></returns>
	bool IsAngleInRange(float angleA, float angleB, float x)
	{
		// 计算的角度差
		float deltaAngle = angleA - angleB;

		// 规范化角度差到 [-π, π]（处理跨越 ±π 的情况）
		while (deltaAngle > Math.PI)
			deltaAngle -= (float)(2 * Math.PI);
		while (deltaAngle < -Math.PI)
			deltaAngle += (float)(2 * Math.PI);

		// 判断是否在范围内
		return Math.Abs(deltaAngle) <= x;
	}

	public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
	{
		base.OnHitNPC(target, hit, damageDone);
	}

	public override bool OnTileCollide(Vector2 oldVelocity)
	{
		return base.OnTileCollide(oldVelocity);
	}

	public override void OnKill(int timeLeft)
	{
		base.OnKill(timeLeft);
	}

	public override bool PreDraw(ref Color lightColor)
	{
		Texture2D texture = ModContent.Request<Texture2D>("Luxcinder/Content/Items/Weapons/DeadStone").Value;
		Owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, Projectile.rotation - MathHelper.ToRadians(135f));

		Main.EntitySpriteDraw(
					texture,
					Projectile.Center - Main.screenPosition,
					null,
					lightColor,
					Projectile.rotation,
					new Vector2(0, texture.Height),
					Projectile.scale * 1f,
					SpriteEffects.None,
		0);

		return false;
	}
}

public class DeadStoneEffectProj : ModProjectile
{
	public override string Texture => "Luxcinder/Common/Empty"; // 使用空贴图

	public override void SetStaticDefaults()
	{

	}

	public override void SetDefaults()
	{
		Projectile.width = 32;
		Projectile.height = 32;

		Projectile.tileCollide = false;
		Projectile.friendly = false;
		Projectile.scale *= 0.6f;
	}

	Player Owner => Main.player[Projectile.owner];

	int count = 0;
	public override void AI()
	{
		count++;

		if (count % 3 == 0)
		{
			for (int j = 0; j < 4; j++)
			{
				int num = Dust.NewDust(Projectile.Center, 0, 0, ModContent.DustType<SourceDust>(), 0f, 0f, 10, Color.White, 1f);
				Main.dust[num].scale *= Main.rand.NextFloat(0.8f, 1.2f);
				Main.dust[num].velocity *= Main.rand.NextFloat(0.2f, 0.6f);
				Main.dust[num].velocity += Projectile.velocity.SafeNormalize(Vector2.Zero) * 2;
			}
		}

		if (count % 1 == 0)
		{
			for (int j = 0; j < 2; j++)
			{
				int num = Dust.NewDust(Projectile.position, Projectile.width, Projectile.height, ModContent.DustType<SourceDust>(), 0f, 0f, 10, Color.White, 1.6f);
				Main.dust[num].velocity *= 0f;
			}
		}

		if(Owner != null && Owner.active && !Owner.dead)
		{
			Vector2 tomouse = (Main.MouseWorld - Owner.Center).SafeNormalize(Vector2.Zero);
			Vector2 projcen = Owner.Center + new Vector2(-3, -3) + tomouse * 30f;
			float angle = 0;
			if (Projectile.ai[0] == 0)
				angle = MathHelper.PiOver4;
			if (Projectile.ai[0] == 1)
				angle = -MathHelper.PiOver4;

			if (Vector2.Distance(Projectile.Center, projcen) > 160) Projectile.velocity += (projcen - Projectile.Center).SafeNormalize(Vector2.Zero).RotatedBy(angle) * 1f;
			if (Vector2.Distance(Projectile.Center, projcen) < 160) Projectile.velocity += (projcen - Projectile.Center).SafeNormalize(Vector2.Zero).RotatedBy(angle) * 1f;
			Projectile.velocity *= 0.8f;
			Projectile.velocity = Projectile.velocity.RotatedBy(Main.rand.NextFloat(-0.05f, 0.05f));

			if (count < 90) Projectile.velocity += (projcen - Projectile.Center).SafeNormalize(Vector2.Zero) * count / 30f;
			if (count > 90) Projectile.velocity += (projcen - Projectile.Center).SafeNormalize(Vector2.Zero) * (count / 20f - 1.5f);
			if (Vector2.Distance(Projectile.Center, projcen) < 24) Projectile.Kill();
		}

		base.AI();
	}

	public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
	{
		base.OnHitNPC(target, hit, damageDone);
	}

	public override bool OnTileCollide(Vector2 oldVelocity)
	{
		return base.OnTileCollide(oldVelocity);
	}

	public override void OnKill(int timeLeft)
	{
		base.OnKill(timeLeft);
	}

	public override bool PreDraw(ref Color lightColor)
	{
		Texture2D texture = ModContent.Request<Texture2D>("Luxcinder/Content/Dusts/SourceDust").Value;
		Texture2D texture2 = ModContent.Request<Texture2D>("Luxcinder/Content/Dusts/SourceDust2").Value;

		Color drawColor = new Color(153, 50, 204, 255);

		Main.EntitySpriteDraw(texture2, Projectile.Center - Main.screenPosition, null, Color.White, 0, texture2.Size() / 2, Projectile.scale * 0.3f, 0, 0f);

		Main.spriteBatch.End();
		Main.spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.Additive, SamplerState.AnisotropicWrap, DepthStencilState.None, RasterizerState.CullNone, null, Main.GameViewMatrix.ZoomMatrix);

		for (int j = 0; j < 1; j++)
		{
			Main.EntitySpriteDraw(texture, Projectile.Center - Main.screenPosition, null, drawColor, 0, texture.Size() / 2, Projectile.scale * 0.3f, 0, 0f);
		}

		Main.spriteBatch.End();
		Main.spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState, DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);

		Main.EntitySpriteDraw(texture2, Projectile.Center - Main.screenPosition, null, new Color(255, 255, 255, 120), 0, texture2.Size() / 2, Projectile.scale * 0.3f, 0, 0f);

		return false;
	}
}