using Terraria.GameContent;
using Terraria.ID;

namespace Luxcinder.Content.Projectiles.FleshSacrificeFang
{
	/// <summary>
	/// 血系特效专用的 dust 选择器。
	/// <para>
	/// 原版设置里关掉「溅血效果」后，<see cref="ChildSafety.Disabled"/> 会变成 false，
	/// 之后 Dust.cs 里 <c>ChildSafety.DangerousDust</c> 会把 DustID.Blood(5)、GreenBlood(227/273)
	/// 这类「危险灰尘」随机替换成灰烟（dust 16）或者直接删掉。
	/// </para>
	/// <para>
	/// 血触手是「隐形贴图 + 纯 dust」画出来的，一旦被替换就整条变灰/消失。
	/// 所以这里统一走一个开关：允许溅血 → 原版血尘；关掉 → 永不被删的安全红雾 Crimson(115)。
	/// </para>
	/// </summary>
	public static class BloodDust
	{
		/// <summary>当前玩家设置下可以安全使用的红色 dust 类型。</summary>
		public static int Type => ChildSafety.Disabled ? DustID.Blood : DustID.Crimson;
	}
}
