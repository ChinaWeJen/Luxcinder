using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Buffs
{
	/// <summary>
	/// 纵火者的灼烧（2026-12-14）：只由纵火者的烈焰箭 / 火场施加，周期性掉血。
	/// 抛弓回旋镖命中带有此灼烧的敌人才会触发爆燃——敌人必须是被纵火者点着的，
	/// 普通的 OnFire（火把、其他武器）不会触发。
	/// </summary>
	public sealed class ArsonistBurn : ModBuff
	{
		public const int TickFrames = 30;
		/// <summary>等价 8 血/秒（4 点/0.5 秒）的 NPC.lifeRegen 负值；走标准火系减益 DoT 结算。</summary>
		public const int LifeRegenPenalty = 16;

		/// <summary>用现成的增益图标，不新增贴图。</summary>
		public override string Texture => "Luxcinder/Content/Buffs/Frostbite";

		public static int BuffType => ModContent.BuffType<ArsonistBurn>();

		public override void SetStaticDefaults()
		{
			Main.debuff[Type] = true;
			Main.pvpBuff[Type] = true;
		}

		public static bool IsBurning(NPC npc) => npc.HasBuff(BuffType);

		public static void Apply(NPC npc, int time) => npc.AddBuff(BuffType, time);

		public override void Update(NPC npc, ref int buffIndex)
		{
			if (npc.life <= 0)
				return;

			if (Main.rand.NextBool(3))
			{
				Dust dust = Dust.NewDustDirect(npc.position, npc.width, npc.height,
					DustID.Torch, Main.rand.NextFloat(-0.8f, 0.8f), -Main.rand.NextFloat(0.3f, 1.2f),
					100, new Color(255, 150, 50), Main.rand.NextFloat(0.8f, 1.4f));
				dust.noGravity = true;
			}

			// 走原版 NPC 减益 DoT 通道（lifeRegen < 0），让所有「火系减益伤害」判定
			// （例如梦魇花的火系增伤/额外扣血）能正确识别纵火 DoT。
			if (npc.lifeRegen > 0)
				npc.lifeRegen = 0;
			npc.lifeRegen -= LifeRegenPenalty;
		}
	}
}
