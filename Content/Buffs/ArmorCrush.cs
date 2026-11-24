using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Content.Buffs
{
	/// <summary>
	/// 碎甲（腐牙匕首处决附带）：持续时间内护甲降低 10 点。
	/// 实际结算在 <c>Common.RotfangDebuffGlobalNPC.ModifyIncomingHit</c> 里按破甲处理，
	/// 不直接改 NPC.defense，避免和原版每帧重算打架。
	/// </summary>
	public sealed class ArmorCrush : ModBuff
	{
		public const int DefenseReduction = 10;

		public override string Texture => "Luxcinder/Content/Buffs/Frostbite";

		public override void SetStaticDefaults()
		{
			Main.debuff[Type] = true;
			Main.pvpBuff[Type] = true;
		}
	}
}
