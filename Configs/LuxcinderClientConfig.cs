using System.ComponentModel;
using Terraria.ModLoader;
using Terraria.ModLoader.Config;

namespace Luxcinder.Configs;

public sealed class LuxcinderClientConfig : ModConfig
{
	public override ConfigScope Mode => ConfigScope.ClientSide;

	public static LuxcinderClientConfig Instance => ModContent.GetInstance<LuxcinderClientConfig>();

	[DefaultValue(1f)]
	[Range(0.75f, 2f)]
	[Increment(0.05f)]
	[DrawTicks]
	/// <summary>
	/// Luxcinder UI 的独立缩放（不受原版 UI 缩放影响）。
	/// </summary>
	public float LuxUiScale { get; set; } = 1f;
}
