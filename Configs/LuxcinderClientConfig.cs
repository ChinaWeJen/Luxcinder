using System.ComponentModel;
using Terraria.ModLoader;
using Terraria.ModLoader.Config;

namespace Luxcinder.Configs;

public enum MissionPanelInitialHorizontalAnchor
{
	[Description("Left")]
	Left,
	[Description("Center")]
	Center,
	[Description("Right")]
	Right,
}

public enum MissionPromptSoundPreset
{
	[Description("None")]
	None,

	[Description("Vanilla: menu open")]
	Vanilla_MenuOpen,

	[Description("Vanilla: menu tick")]
	Vanilla_MenuTick,

	[Description("Vanilla: metal tink")]
	Vanilla_Tink,

	[Description("Vanilla: magic (Item4)")]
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
	public float RaniaDialogueSpeedMultiplier { get; set; } = 0.6f;

	[Header("GloomMessenger")]
	[DefaultValue(0f)]
	[Range(-1000f, 1000f)]
	[Increment(2f)]
	[DrawTicks]
	public float GloomMessengerOffsetUpPixels { get; set; }

	[DefaultValue(0f)]
	[Range(-1000f, 1000f)]
	[Increment(2f)]
	[DrawTicks]
	public float GuideOffsetRightPixels { get; set; }

	[DefaultValue(true)]
	public bool GuideEnableDrag { get; set; } = true;

	[DefaultValue(0f)]
	[Range(-1000f, 1000f)]
	[Increment(2f)]
	[DrawTicks]
	public float GuideFunctionOffsetX { get; set; }

	[DefaultValue(0f)]
	[Range(-1000f, 1000f)]
	[Increment(2f)]
	[DrawTicks]
	public float GuideFunctionOffsetY { get; set; }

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
