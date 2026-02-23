using System.ComponentModel;
using Terraria.ModLoader;
using Terraria.ModLoader.Config;

namespace Luxcinder.Configs;

public enum MissionPanelInitialHorizontalAnchor
{
	[Description("左侧")]
	Left,
	[Description("中间")]
	Center,
	[Description("右侧")]
	Right,
}

public enum MissionPromptSoundPreset
{
	[Description("无")]
	None,

	[Description("原版：菜单打开")]
	Vanilla_MenuOpen,

	[Description("原版：菜单提示")]
	Vanilla_MenuTick,

	[Description("原版：金属叮")]
	Vanilla_Tink,

	[Description("原版：魔法音效(Item4)")]
	Vanilla_Item4,
}

public sealed class LuxcinderClientConfig : ModConfig
{
	public override ConfigScope Mode => ConfigScope.ClientSide;

	public static LuxcinderClientConfig Instance => ModContent.GetInstance<LuxcinderClientConfig>();

	[Header("UIScale")]
	[DefaultValue(1f)]
	[Range(0.75f, 2f)]
	[Increment(0.05f)]
	[DrawTicks]
	/// <summary>
	/// Luxcinder UI 的独立缩放（不受原版 UI 缩放影响）。
	/// </summary>
	public float LuxUiScale { get; set; } = 1f;

	[Header("Dialogue")]
	[DefaultValue(25f)]
	[Range(5f, 80f)]
	[Increment(1f)]
	[DrawTicks]
	public float DialogueBaseCharsPerSecond { get; set; } = 25f;

	[DefaultValue(0.6f)]
	[Range(0.2f, 3f)]
	[Increment(0.05f)]
	[DrawTicks]
	public float SiayDialogueSpeedMultiplier { get; set; } = 0.6f;

	[Header("MissionUI")]
	[DefaultValue(MissionPanelInitialHorizontalAnchor.Center)]
	public MissionPanelInitialHorizontalAnchor MissionPanelInitialAnchor { get; set; } = MissionPanelInitialHorizontalAnchor.Center;

	[DefaultValue(40f)]
	[Range(0f, 200f)]
	[Increment(2f)]
	[DrawTicks]
	public float MissionPanelScreenMarginPixels { get; set; } = 40f;

	[DefaultValue(MissionPromptSoundPreset.Vanilla_MenuOpen)]
	public MissionPromptSoundPreset MissionPromptAcceptedSound { get; set; } = MissionPromptSoundPreset.Vanilla_MenuOpen;

	[DefaultValue(MissionPromptSoundPreset.Vanilla_Item4)]
	public MissionPromptSoundPreset MissionPromptCompletedSound { get; set; } = MissionPromptSoundPreset.Vanilla_Item4;

	[DefaultValue(0.9f)]
	[Range(0f, 1.5f)]
	[Increment(0.05f)]
	[DrawTicks]
	public float MissionPromptSoundVolume { get; set; } = 0.9f;
}
