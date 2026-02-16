namespace Luxcinder.Functions.UISystem.UICore;

public enum LuxUIScaleMode
{
	/// <summary>
	/// 跟随 Terraria 的 Main.UIScaleMatrix（会随“UI 缩放”设置变化）。
	/// </summary>
	TerrariaUiScale,

	/// <summary>
	/// 使用固定像素坐标系（不吃 Main.UIScale），并可用 <see cref="LuxUI.FixedScale"/> 做 Luxcinder 自己的缩放。
	/// </summary>
	FixedPixels
}

