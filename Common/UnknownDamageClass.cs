//未知伤害类型的注册
using Terraria.ModLoader;

namespace Luxcinder.Common
{
	public class UnknownDamageClass : DamageClass
	{
		internal static UnknownDamageClass Instance;

		public override void Load() => Instance = this;
		public override void Unload() => Instance = null;

		public override StatInheritanceData GetModifierInheritance(DamageClass damageClass)
		{
			if (damageClass == Generic)
				return StatInheritanceData.Full;
			return StatInheritanceData.None;
		}
	}
}