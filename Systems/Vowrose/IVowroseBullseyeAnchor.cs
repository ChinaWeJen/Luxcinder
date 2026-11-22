using Microsoft.Xna.Framework;
using Terraria;

namespace Luxcinder.Systems.Vowrose
{
	/// <summary>
	/// 誓约靶心 · 自定义受击区锚点（2026-11-19）。
	/// <para>
	/// 靶心默认落在 <see cref="NPC.Hitbox"/> 内的随机点；但有些敌人<b>受击区根本不是矩形命中箱</b>
	/// （例：梦魇核心只有"眼睛"能打，躯干只是贴图），照默认规则靶心会落在打不到的躯干上、永远射不中。
	/// 这类敌人在自己的 <c>ModNPC</c> 上实现本接口，把靶心限制在真正能被打到的圆形区域内。
	/// </para>
	/// <para>
	/// 只影响<b>生成位置</b>：判定与回血仍走 <c>VowroseGNPC.ModifyHitByProjectile</c>（真被打中才结算），
	/// 所以"锚点区域 = 这个怪实际能被打到的区域"是调用方的责任。
	/// </para>
	/// </summary>
	public interface IVowroseBullseyeAnchor
	{
		/// <summary>世界坐标：可受击区域的中心。</summary>
		Vector2 BullseyeAnchorCenter { get; }

		/// <summary>像素：可受击区域的半径（生成时会再乘 0.55 留边，避免压在判定边缘打不中）。</summary>
		float BullseyeAnchorRadius { get; }
	}
}
