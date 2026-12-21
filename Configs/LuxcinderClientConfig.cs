using System.ComponentModel;

using Terraria;
using Terraria.ModLoader;
using Terraria.ModLoader.Config;

namespace Luxcinder.Configs;

public enum MainMenuFontSize
{
	Standard,
	Small,
	Large,
}

public enum OceanSurfaceMode
{
	Classic2D,
	Layered25D,
}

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

	[Header("BossIntroductions")]
	[DefaultValue(true)]
	public bool BossIntroEnabled { get; set; } = true;

	[Header("Ocean")]
	[DefaultValue(OceanSurfaceMode.Layered25D)]
	public OceanSurfaceMode OceanSurface { get; set; } = OceanSurfaceMode.Layered25D;

	[Header("UIScale")]
	[DefaultValue(1f)]
	[Range(0.75f, 2f)]
	[Increment(0.05f)]
	[DrawTicks]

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

	[DefaultValue(DialogueAnimationPreset.Standard)]
	[DrawTicks]
	public DialogueAnimationPreset DialogueAnimationSpeed { get; set; } = DialogueAnimationPreset.Standard;

	[DefaultValue(DialogueFontPreset.OrangeFont)]
	[DrawTicks]
	public DialogueFontPreset DialogueFont { get; set; } = DialogueFontPreset.OrangeFont;

	[Header("RaniaDialogueLayout")]
	[DefaultValue(true)]
	public bool RaniaEnableDrag { get; set; } = true;

	[DefaultValue(0.21f)]
	public float RaniaPanelLeft { get; set; } = 0.21f;

	[DefaultValue(0.32f)]
	public float RaniaPanelTop { get; set; } = 0.32f;

	[DefaultValue(1f)]
	[Range(0.5f, 1.5f)]
	[Increment(0.05f)]
	public float RaniaCompositionScale { get; set; } = 1f;

	[DefaultValue(0f)]
	public float RaniaCompositionOffsetX { get; set; }

	[DefaultValue(0f)]
	public float RaniaCompositionOffsetY { get; set; }

	[DefaultValue(0.62f)]
	[Range(0.05f, 1f)]
	[Increment(0.01f)]
	[DrawTicks]
	public float RaniaPanelWidth { get; set; } = 0.62f;

	[DefaultValue(620f)]
	[Range(32f, 1400f)]
	[Increment(4f)]
	[DrawTicks]
	public float RaniaPanelMinWidth { get; set; } = 620f;

	[DefaultValue(1250f)]
	[Range(100f, 1800f)]
	[Increment(4f)]
	[DrawTicks]
	public float RaniaPanelMaxWidth { get; set; } = 1250f;

	[DefaultValue(24f)]
	[Range(0f, 32f)]
	[Increment(1f)]
	[DrawTicks]
	public float RaniaPanelPadding { get; set; } = 24f;

	[DefaultValue(410f)]
	[Range(32f, 600f)]
	[Increment(2f)]
	[DrawTicks]
	public float RaniaPanelAvatarWidth { get; set; } = 410f;

	[DefaultValue(370f)]
	[Range(32f, 600f)]
	[Increment(2f)]
	[DrawTicks]
	public float RaniaPanelAvatarHeight { get; set; } = 370f;

	[DefaultValue(-300f)]
	public float RaniaAvatarOffsetX { get; set; } = -300f;

	[DefaultValue(-72f)]
	public float RaniaAvatarOffsetY { get; set; } = -72f;

	[DefaultValue(480f)]
	[Range(32f, 800f)]
	[Increment(4f)]
	[DrawTicks]
	public float RaniaOptionPanelMinWidth { get; set; } = 480f;

	[DefaultValue(500f)]
	[Range(100f, 800f)]
	[Increment(4f)]
	[DrawTicks]
	public float RaniaOptionPanelMaxWidth { get; set; } = 500f;

	[DefaultValue(92f)]
	[Range(16f, 200f)]
	[Increment(2f)]
	[DrawTicks]
	public float RaniaOptionPanelMinHeight { get; set; } = 92f;

	[DefaultValue(22f)]
	[Range(0f, 32f)]
	[Increment(1f)]
	[DrawTicks]
	public float RaniaOptionPanelSpacing { get; set; } = 22f;

	[DefaultValue(53f)]
	[Range(0f, 64f)]
	[Increment(1f)]
	[DrawTicks]
	public float RaniaOptionsOffsetFromPanelBottom { get; set; } = 53f;

	[DefaultValue(1.15f)]
	[Range(0.5f, 2f)]
	[Increment(0.05f)]
	[DrawTicks]
	public float RaniaDialoguePanelScale { get; set; } = 1.15f;

	[DefaultValue(1.4f)]
	[Range(0.5f, 2f)]
	[Increment(0.05f)]
	[DrawTicks]
	public float RaniaOptionPanelScale { get; set; } = 1.4f;

	[DefaultValue(false)]
	public bool RaniaResetLayout { get; set; }

	[Header("MainMenu")]
	[DefaultValue(false)]
	public bool UseSplitMainMenu { get; set; }

	[DefaultValue(true)]
	public bool UseChineseMainMenuFont { get; set; } = true;

	[DefaultValue(MainMenuFontSize.Standard)]
	public MainMenuFontSize MenuFontSize { get; set; } = MainMenuFontSize.Standard;

	[Header("NightmareBoss")]
	[DefaultValue(true)]
	public bool NightmareArenaCameraLock { get; set; } = true;

	public override void OnChanged()
	{
		if (RaniaResetLayout)
		{
			RaniaCompositionScale = 1f;
			RaniaCompositionOffsetX = 0f;
			RaniaCompositionOffsetY = 0f;
			RaniaPanelLeft = 0.21f;
			RaniaPanelTop = 0.32f;
			RaniaPanelWidth = 0.62f;
			RaniaPanelMinWidth = 620f;
			RaniaPanelMaxWidth = 1250f;
			RaniaPanelPadding = 24f;
			RaniaPanelAvatarWidth = 410f;
			RaniaPanelAvatarHeight = 370f;
			RaniaAvatarOffsetX = -300f;
			RaniaAvatarOffsetY = -72f;
			RaniaOptionPanelMinWidth = 480f;
			RaniaOptionPanelMaxWidth = 500f;
			RaniaOptionPanelMinHeight = 92f;
			RaniaOptionPanelSpacing = 22f;
			RaniaOptionsOffsetFromPanelBottom = 53f;
			RaniaDialoguePanelScale = 1.15f;
			RaniaOptionPanelScale = 1.4f;
			RaniaResetLayout = false;
		}

		Common.Diagnostics.SpriteBatchLeakProbe.RuntimeEnabled = SpriteBatchLeakProbe;
	}

	[Header("GloomMessenger")]
	[DefaultValue(true)]
	public bool ConstructionEffectsEnhanced { get; set; } = true;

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

	[Header("Diagnostics")]
	[DefaultValue(false)]
	public bool SpriteBatchLeakProbe { get; set; }
}
