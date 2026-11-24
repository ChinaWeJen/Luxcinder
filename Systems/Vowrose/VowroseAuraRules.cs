using Luxcinder.Content.Buffs.Vowrose;
using Terraria.ModLoader;
using VowroseItem = Luxcinder.Content.Items.Mission.Vowrose;

namespace Luxcinder.Systems.Vowrose
{
	/// <summary>职业轨道：由手持武器决定（近战 > 召唤 > 远程 > 魔法 > 职业外）。</summary>
	internal enum VowroseClass : byte
	{
		Melee,
		Summon,
		Ranged,
		Magic,
		Other,
	}

	/// <summary>双圈判定规则（数值集中在此，便于后续平衡）。</summary>
	internal static class VowroseAuraRules
	{
		public const float OuterTilesStand = 50f;   // 大圈（静止）
		public const float InnerTilesStand = 25f;   // 小圈（静止）
		public const float OuterTilesMove = 55f;    // 大圈（移动，+5 格）
		public const float InnerTilesMove = 20f;    // 小圈（移动，-5 格）
		public const int BuffDuration = 180;        // 续杯时长：3 秒（在圈内持续刷新，出圈后即自然消退）

		public static bool IsWearing(Player player)
		{
			int type = ModContent.ItemType<VowroseItem>();
			var armor = player.armor;
			for (int i = 0; i < armor.Length; i++)
			{
				if (!armor[i].IsAir && armor[i].type == type)
					return true;
			}
			return false;
		}

		public static VowroseClass GetClass(Player player)
		{
			Item held = player.HeldItem;
			if (held.IsAir)
				return VowroseClass.Other;
			if (held.CountsAsClass(Terraria.ModLoader.DamageClass.Melee))
				return VowroseClass.Melee;
			if (held.CountsAsClass(Terraria.ModLoader.DamageClass.Summon))
				return VowroseClass.Summon;
			if (held.CountsAsClass(Terraria.ModLoader.DamageClass.Ranged))
				return VowroseClass.Ranged;
			if (held.CountsAsClass(Terraria.ModLoader.DamageClass.Magic))
				return VowroseClass.Magic;
			return VowroseClass.Other;
		}

		public static int OuterDebuff(VowroseClass cls) => cls switch
		{
			VowroseClass.Melee => ModContent.BuffType<VowroseTornOath>(),
			VowroseClass.Summon => ModContent.BuffType<VowroseSoulMark>(),
			VowroseClass.Ranged => ModContent.BuffType<VowroseAimLock>(),
			VowroseClass.Magic => ModContent.BuffType<VowroseManaAftermath>(),
			_ => ModContent.BuffType<VowroseJudgement>(),
		};

		public static int InnerBuff(VowroseClass cls) => cls switch
		{
			VowroseClass.Melee => ModContent.BuffType<VowroseOathHeat>(),
			VowroseClass.Summon => ModContent.BuffType<VowroseOathDodge>(),
			VowroseClass.Ranged => ModContent.BuffType<VowroseAimStance>(),
			VowroseClass.Magic => ModContent.BuffType<VowroseResonance>(),
			_ => ModContent.BuffType<VowroseRoseDefend>(),
		};

		/// <summary>
		/// 换武器漂移封堵（2026-11-13）：上 buff 前清掉同槽位其他四系的 buff——
		/// 切换武器=换效果，不叠效果。否则切武器轮换可在 3s 续杯窗口里把五系 buff 全白嫖上身。
		/// 注意：多佩戴者不同职业时外圈减益会互相顶替（每 3s 摆一次），按"一个目标同一时刻只吃一系"语义处理。
		/// </summary>
		public static void ClearOtherOuter(NPC npc, VowroseClass cls)
		{
			int keep = OuterDebuff(cls);
			for (int i = 0; i <= 4; i++)
			{
				int id = OuterDebuff((VowroseClass)i);
				if (id != keep)
				{
					int idx = npc.FindBuffIndex(id);
					if (idx != -1)
						npc.DelBuff(idx);
				}
			}
		}

		/// <summary>
		/// 内圈语义（2026-11-15）：敌人一旦踏进小圈，外圈减益<b>立即失效</b>——
		/// 小圈是敌人的庇护区（也是玩家的安全区），减益只在 inner &lt; r ≤ outer 的环带内成立。
		/// 返回是否真的清掉了东西（调用方据此决定要不要 netUpdate）。
		/// </summary>
		public static bool ClearAllOuter(NPC npc)
		{
			bool removed = false;
			for (int i = 0; i <= 4; i++)
			{
				int idx = npc.FindBuffIndex(OuterDebuff((VowroseClass)i));
				if (idx != -1)
				{
					npc.DelBuff(idx);
					removed = true;
				}
			}
			return removed;
		}

		public static void ClearOtherInner(Player player, VowroseClass cls)
		{
			int keep = InnerBuff(cls);
			for (int i = 0; i <= 4; i++)
			{
				int id = InnerBuff((VowroseClass)i);
				if (id != keep)
					player.ClearBuff(id);
			}
		}
	}

	/// <summary>双圈配色（大圈=暗警示色，小圈=亮庇护色；职业外=白银誓约系）。</summary>
	internal static class VowroseAuraPalette
	{
		public static void GetColors(VowroseClass cls, out Color outer, out Color inner)
		{
			outer = cls switch
			{
				VowroseClass.Melee => new Color(150, 30, 45),
				VowroseClass.Ranged => new Color(160, 110, 20),
				VowroseClass.Magic => new Color(110, 60, 170),
				VowroseClass.Summon => new Color(70, 140, 80),
				_ => new Color(120, 125, 135),
			};
			inner = cls switch
			{
				VowroseClass.Melee => new Color(255, 140, 90),
				VowroseClass.Ranged => new Color(255, 190, 80),
				VowroseClass.Magic => new Color(220, 160, 255),
				VowroseClass.Summon => new Color(150, 255, 130),
				_ => new Color(255, 235, 240),
			};
		}
	}
}
