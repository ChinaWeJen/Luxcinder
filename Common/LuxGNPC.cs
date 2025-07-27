using Luxcinder.Content.Dusts;
using Luxcinder.Content.Items.Weapons;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;

namespace Luxcinder.Common;
public class LuxGNPC : GlobalNPC
{
	public override bool InstancePerEntity => true;

	//变量
	//永久计时器,这个计时器不会被重置
	public int drawcount = 0;
	//DeadStone吸取状态,因为可能会被多体吸取,所以要有记录
	public bool Guiding = false;
	public int GuidingReset = 0;
	public int Guidingcount = 0;
	public int GuidingNum = 0;
	public List<int> guider = [];

	public override void UpdateLifeRegen(NPC npc, ref int damage)
	{
	}

	//变量重设,针对于buff施加的变量的重置
	public override void ResetEffects(NPC npc)
	{
		
	}

	public override bool PreAI(NPC npc)
	{
		drawcount++;

		if (Guiding)
		{
			Guidingcount++;

			if (drawcount % 4 == 0)
			{
				for (int j = 0; j < 2; j++)
				{
					int num = Dust.NewDust(npc.position, npc.width, npc.height, ModContent.DustType<SourceDust>(), 0f, 0f, 10, Color.White, 1f);
					Main.dust[num].scale *= Main.rand.NextFloat(0.8f, 1.5f);
					Main.dust[num].velocity = new Vector2(0, -2).RotatedBy(Main.rand.NextFloat(-0.1f, 0.1f));
					if (Main.rand.NextBool(4))
					{
						Main.dust[num].scale *= 0.5f;
						Main.dust[num].velocity *= 0.5f;
					}
				}
			}
		}

		return base.PreAI(npc);
	}

	public override void PostAI(NPC npc)
	{
		if (Guiding && GuidingNum > 0 && guider.Count() > 0)
		{
			//一个稍微随机一点的时间
			if((Guidingcount > 30 && Main.rand.NextBool(9))
				|| Guidingcount > 60)
			{
				for (int i = 0; i < guider.Count(); i++)
				{
					Player player = Main.player[guider[i]];
					int mode = Main.rand.Next(5);
					float angle = 0;
					if(mode == 0) angle = MathHelper.PiOver4;
					if(mode == 1) angle = -MathHelper.PiOver4;
					Projectile proj = Projectile.NewProjectileDirect(new EntitySource_Parent(npc), npc.Center,
							(player.Center - npc.Center).SafeNormalize(Vector2.Zero).
							RotatedBy(angle) * 6,
							ModContent.ProjectileType<DeadStoneEffectProj>(), 1, 8, player.whoAmI, mode);//0和1为两种旋转法
				}

				Guidingcount = 0;
			}
		}

		//非buff变量重设
		if (!Guiding) Guidingcount = 0;
		Guiding = false;
		GuidingNum = 0;
		guider = [];
	}

	public override void ModifyHitByItem(NPC npc, Player player, Item item, ref NPC.HitModifiers modifiers)
	{

	}

	public override void ModifyHitByProjectile(NPC npc, Projectile projectile, ref NPC.HitModifiers modifiers)
	{

	}
}
