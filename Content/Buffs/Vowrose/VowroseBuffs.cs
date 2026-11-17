using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Content.Buffs.Vowrose
{
	/// <summary>
	/// 誓约玫瑰（Vowrose）双圈仪式的 buff 族。
	/// 贴图统一使用空白占位符（Assets/Textures/Buffs/VowrosePlaceholder），后续替换正式图。
	/// 文案统一走 Localization 的 Buffs.* 节。
	/// </summary>
	public abstract class VowroseBuffRoot : ModBuff
	{
		public override string Texture => "Luxcinder/Assets/Textures/Buffs/VowrosePlaceholder";
	}

	/// <summary>小圈内：玩家侧增益（内圈 buff）。</summary>
	public abstract class VowrosePlayerBuff : VowroseBuffRoot
	{
		public override void SetStaticDefaults()
		{
			Main.buffNoSave[Type] = true;
			Main.pvpBuff[Type] = false;
		}
	}

	/// <summary>大圈-小圈环带：敌方减益（外圈 debuff），出圈后靠剩余时长自然消退。</summary>
	public abstract class VowroseEnemyBuff : VowroseBuffRoot
	{
		public override void SetStaticDefaults()
		{
			Main.debuff[Type] = true;
			Main.buffNoSave[Type] = true;
			Main.pvpBuff[Type] = false;
		}
	}


	/// <summary>近战 · 誓言热流：贴脸命中回 1 生命，连续命中不中断则攻速升温。</summary>
	public sealed class VowroseOathHeat : VowrosePlayerBuff
	{
		public override void Update(Player player, ref int buffIndex)
		{
			var vp = player.GetModPlayer<Systems.Vowrose.VowrosePlayer>();
			int stacks = System.Math.Min(vp.MeleeHeatStack, 5);
			if (stacks > 0)
				player.GetAttackSpeed(Terraria.ModLoader.DamageClass.Melee) += 0.02f * stacks;
		}
	}

	/// <summary>
	/// 远程 · 誓约靶心（2026-11-15 改版）：撤掉原「站桩蓄力」（移动即清零、贴脸站桩挨打，实战太弱），
	/// 改为内圈内敌身浮现靶心：远程命中靶心回 20 生命，命中后 10s 冷却，且须敌人重新进入内圈才会再浮现。
	/// 靶心的生成/判定/绘制都在 <see cref="Systems.Vowrose.VowroseAuraSystem"/>；
	/// 本 buff 只承担「内圈内有敌人」期间的常驻 +10% 远程伤害与图标标识。
	/// </summary>
	public sealed class VowroseAimStance : VowrosePlayerBuff
	{
		public override void Update(Player player, ref int buffIndex)
		{
			player.GetDamage(Terraria.ModLoader.DamageClass.Ranged) += 0.10f;
		}
	}

	/// <summary>魔法 · 共鸣余烬：耗魔降低 5%，魔法暴击时散发魔力余烬。</summary>
	public sealed class VowroseResonance : VowrosePlayerBuff
	{
		public override void Update(Player player, ref int buffIndex)
		{
			player.manaCost *= 0.95f;
		}
	}

	/// <summary>
	/// 召唤 · 誓约闪避（2026-11-15，取代原「誓约魂穿」冲刺——冲刺已废用）：
	/// 内圈庇护期间（有敌人站在小圈里）本 buff 挂身，此时
	/// <see cref="Systems.Vowrose.VowrosePlayer.ConsumableDodge"/> 才会生效：<b>完全无视一次可闪避的伤害</b>，70 秒一次。
	/// <b>一次性消耗品</b>：闪避成功即被删掉，且冷却期间内圈增益的补发被闸住——敌人重新进内圈也不会补回来。
	/// 本 buff 只作"闸门"与图标标识；判定、冷却与特效都在 <see cref="Systems.Vowrose.VowrosePlayer"/>。
	/// </summary>
	public sealed class VowroseOathDodge : VowrosePlayerBuff
	{
	}

	/// <summary>职业外 · 蔷薇反祝：受到敌人近身伤害时反弹 8% 伤害（反射逻辑在 VowrosePlayer.ModifyHurt）。</summary>
	public sealed class VowroseRoseDefend : VowrosePlayerBuff
	{
	}


	/// <summary>近战 · 破誓之痕：每次近战命中叠 1 层（上限 5，9 秒不刷新清零），每层受到的近战伤害 +4%（见 VowroseGNPC）。</summary>
	public sealed class VowroseTornOath : VowroseEnemyBuff
	{
		public override void Update(NPC npc, ref int buffIndex)
		{
			if (Main.rand.NextBool(6))
			{
				Dust dust = Dust.NewDustDirect(npc.position, npc.width, npc.height,
					Terraria.ID.DustID.Blood, 0f, 0f, 100, default, 1.1f);
				dust.noGravity = true;
				dust.velocity *= 0.4f;
			}
		}
	}

	/// <summary>远程 · 锁定符号：每次远程命中叠 1 层（上限 5），每层增伤 4%（见 VowroseGNPC）。</summary>
	public sealed class VowroseAimLock : VowroseEnemyBuff
	{
	}

	/// <summary>
	/// 魔法 · 魔力余波（2026-11-16 改版，取代「法力虹吸」）：
	/// 该目标被魔法<b>暴击</b>命中累计 3 次时，在它身上炸开半径 3 格的余波
	/// （伤害 = 魔法武器面板 ×150%，波及范围内的敌人挂 <see cref="VowroseManaPierce"/>）。
	/// 计数与触发在 <see cref="Systems.Vowrose.VowrosePlayer"/>，爆炸实体是
	/// <c>Content/Projectiles/Vowrose/VowroseManaBurst</c>。
	/// </summary>
	public sealed class VowroseManaAftermath : VowroseEnemyBuff
	{
		public override void Update(NPC npc, ref int buffIndex)
		{
			if (Main.rand.NextBool(8))
			{
				Dust dust = Dust.NewDustDirect(npc.position, npc.width, npc.height,
					Terraria.ID.DustID.ManaRegeneration, 0f, 0f, 100, default, 1.0f);
				dust.noGravity = true;
				dust.velocity = npc.velocity * 0.2f;
			}
		}
	}

	/// <summary>
	/// 魔法 · 魔力侵蚀：被余波冲击后的 3 秒内，受到的伤害无视该目标 5% 的防御
	/// （<c>NPC.HitModifiers.ScalingArmorPenetration += 0.05</c>，见 VowroseGNPC）。
	/// </summary>
	public sealed class VowroseManaPierce : VowroseEnemyBuff
	{
		public override void Update(NPC npc, ref int buffIndex)
		{
			if (Main.rand.NextBool(12))
			{
				Dust dust = Dust.NewDustDirect(npc.position, npc.width, npc.height,
					Terraria.ID.DustID.PurpleTorch, 0f, 0f, 100, default, 0.9f);
				dust.noGravity = true;
			}
		}
	}

	/// <summary>召唤 · 灵魂标记：召唤物对此目标伤害 ×1.2；佩戴者（召唤流）受到的伤害也 ×1.2（见 VowroseGNPC / VowrosePlayer）。</summary>
	public sealed class VowroseSoulMark : VowroseEnemyBuff
	{
		public override void Update(NPC npc, ref int buffIndex)
		{
			if (Main.rand.NextBool(10))
			{
				Dust dust = Dust.NewDustDirect(npc.position, npc.width, npc.height,
					Terraria.ID.DustID.SolarFlare, 0f, 0f, 100, default, 1.0f);
				dust.noGravity = true;
			}
		}
	}

	/// <summary>职业外 · 蔷薇裁决：非 Boss、血量 ≤ 3% 时立即斩杀（执行逻辑在 VowroseAuraSystem）。</summary>
	public sealed class VowroseJudgement : VowroseEnemyBuff
	{
	}
}
