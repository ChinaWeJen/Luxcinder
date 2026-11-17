using System.ComponentModel;

using Terraria;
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

	[Header("RaniaDialogueLayout")]
	[DefaultValue(true)]
	public bool RaniaEnableDrag { get; set; } = true;

	[DefaultValue(true)]
	public bool RaniaEnableDialogueHistory { get; set; } = true;

	[DefaultValue(10f)]
	[Range(2f, 10f)]
	[Increment(1f)]
	[DrawTicks]
	public float RaniaHistoryBoxSpacing { get; set; } = 10f;

	[DefaultValue(0.9f)]
	[Range(0.5f, 1f)]
	[Increment(0.05f)]
	[DrawTicks]
	public float RaniaHistoryBoxScale { get; set; } = 0.9f;

	[DefaultValue(0.9f)]
	[Range(0.5f, 1f)]
	[Increment(0.05f)]
	[DrawTicks]
	public float RaniaHistoryTextScale { get; set; } = 0.9f;

	[DefaultValue(10f)]
	[Range(4f, 30f)]
	[Increment(1f)]
	[DrawTicks]
	public float RaniaHistoryMaxCount { get; set; } = 10f;

	[DefaultValue(0.4371874f)]
	public float RaniaPanelLeft { get; set; } = 0.4371874f;

	[DefaultValue(0.16703704f)]
	public float RaniaPanelTop { get; set; } = 0.16703704f;

	[DefaultValue(0.34f)]
	[Range(0.05f, 1f)]
	[Increment(0.01f)]
	[DrawTicks]
	public float RaniaPanelWidth { get; set; } = 0.34f;

	[DefaultValue(148.0745f)]
	[Range(32f, 600f)]
	[Increment(4f)]
	[DrawTicks]
	public float RaniaPanelMinWidth { get; set; } = 148.0745f;

	[DefaultValue(583.49023f)]
	[Range(100f, 1000f)]
	[Increment(4f)]
	[DrawTicks]
	public float RaniaPanelMaxWidth { get; set; } = 583.49023f;

	[DefaultValue(20f)]
	[Range(0f, 32f)]
	[Increment(1f)]
	[DrawTicks]
	public float RaniaPanelPadding { get; set; } = 20f;

	[DefaultValue(249.3549f)]
	[Range(32f, 400f)]
	[Increment(2f)]
	[DrawTicks]
	public float RaniaPanelAvatarWidth { get; set; } = 249.3549f;

	[DefaultValue(413.721f)]
	[Range(32f, 600f)]
	[Increment(2f)]
	[DrawTicks]
	public float RaniaPanelAvatarHeight { get; set; } = 413.721f;

	[DefaultValue(-229f)]
	public float RaniaAvatarOffsetX { get; set; } = -229f;

	[DefaultValue(52f)]
	public float RaniaAvatarOffsetY { get; set; } = 52f;

	[DefaultValue(160f)]
	[Range(32f, 600f)]
	[Increment(4f)]
	[DrawTicks]
	public float RaniaOptionPanelMinWidth { get; set; } = 160f;

	[DefaultValue(420f)]
	[Range(100f, 800f)]
	[Increment(4f)]
	[DrawTicks]
	public float RaniaOptionPanelMaxWidth { get; set; } = 420f;

	[DefaultValue(42f)]
	[Range(16f, 200f)]
	[Increment(2f)]
	[DrawTicks]
	public float RaniaOptionPanelMinHeight { get; set; } = 42f;

	[DefaultValue(12f)]
	[Range(0f, 32f)]
	[Increment(1f)]
	[DrawTicks]
	public float RaniaOptionPanelSpacing { get; set; } = 6f;

	[DefaultValue(12f)]
	[Range(0f, 64f)]
	[Increment(1f)]
	[DrawTicks]
	public float RaniaOptionsOffsetFromPanelBottom { get; set; } = 12f;

	[DefaultValue(1.1576248f)]
	[Range(0.5f, 2f)]
	[Increment(0.05f)]
	[DrawTicks]
	public float RaniaDialoguePanelScale { get; set; } = 1.1576248f;

	[DefaultValue(1f)]
	[Range(0.5f, 2f)]
	[Increment(0.05f)]
	[DrawTicks]
	public float RaniaOptionPanelScale { get; set; } = 1f;

	[DefaultValue(false)]
	public bool RaniaResetLayout { get; set; }

	public override void OnChanged()
	{
		if (UseStartupMenuMusic && Main.gameMenu)
		{
			// 配置开启瞬间，若在主菜单则立即切到启动主题曲
			Main.newMusic = MusicLoader.GetMusicSlot(ModContent.GetInstance<Luxcinder>(), "Assets/Music/Menu/StartupTheme");
		}
		if (RaniaResetLayout)
		{
			RaniaPanelLeft = 0.4371874f;
			RaniaPanelTop = 0.16703704f;
			RaniaPanelWidth = 0.34f;
			RaniaPanelMinWidth = 148.0745f;
			RaniaPanelMaxWidth = 583.49023f;
			RaniaPanelPadding = 20f;
			RaniaPanelAvatarWidth = 249.3549f;
			RaniaPanelAvatarHeight = 413.721f;
			RaniaAvatarOffsetX = -229f;
			RaniaAvatarOffsetY = 52f;
			RaniaOptionPanelMinWidth = 160f;
			RaniaOptionPanelMaxWidth = 420f;
			RaniaOptionPanelMinHeight = 42f;
			RaniaOptionPanelSpacing = 6f;
			RaniaOptionsOffsetFromPanelBottom = 12f;
			RaniaDialoguePanelScale = 1.1576248f;
			RaniaOptionPanelScale = 1f;
			RaniaHistoryBoxSpacing = 10f;
			RaniaHistoryBoxScale = 0.9f;
			RaniaHistoryTextScale = 0.9f;
			RaniaHistoryMaxCount = 10f;
			RaniaResetLayout = false;
		}
	}

	[Header("MenuMusic")]
	[DefaultValue(false)]
	public bool UseStartupMenuMusic { get; set; } = false;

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
}
