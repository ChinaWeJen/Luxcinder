using Luxcinder.Content.Buffs;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Common;

/// <summary>
/// 腐牙匕首的减益结算：
/// 碎甲 = 命中时按破甲处理（等效护甲 -10），避免直接改 NPC.defense 被原版每帧重算覆盖。
/// 注意：本类**不能**放进名为 <c>GlobalNPC</c> 的命名空间，否则会遮蔽 <see cref="GlobalNPC"/> 类型本身。
/// </summary>
public sealed class RotfangDebuffGlobalNPC : GlobalNPC
{
	public override void ModifyIncomingHit(NPC npc, ref NPC.HitModifiers modifiers)
	{
		if (npc.HasBuff(ModContent.BuffType<ArmorCrush>()))
			modifiers.ArmorPenetration += ArmorCrush.DefenseReduction;
	}
}
