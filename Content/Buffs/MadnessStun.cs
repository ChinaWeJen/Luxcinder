using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Content.Buffs
{
	/// <summary>癫狂失败反噬：无法移动 1.5 秒，面板免伤 -10%（由 WickedBloodDaggerPlayer 应用）。</summary>
	public sealed class MadnessStun : ModBuff
	{
		public override string Texture => "Luxcinder/Content/Buffs/Frostbite";

		public override void SetStaticDefaults()
		{
			Main.debuff[Type] = true;
			Main.pvpBuff[Type] = true;
		}
	}
}
