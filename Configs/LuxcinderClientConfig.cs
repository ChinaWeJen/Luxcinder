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
	[Label("Luxcinder UI 缩放")]
	[Tooltip("独立于原版 UI 缩放（设置里的 100%/130% 等）。\n这会影响：任务栏按钮、接取任务 UI、任务日志 UI、建造/修复材料提示。")]
	[DefaultValue(1f)]
	[Range(0.75f, 2f)]
	[Increment(0.05f)]
	[DrawTicks]
	/// <summary>
	/// Luxcinder UI 的独立缩放（不受原版 UI 缩放影响）。
	/// </summary>
	public float LuxUiScale { get; set; } = 1f;

	[Header("Dialogue")]
	[Label("对话打字机基础速度")]
	[Tooltip("所有 NPCChat2 对话的基础打字机速度（字符/秒）。")]
	[DefaultValue(25f)]
	[Range(5f, 80f)]
	[Increment(1f)]
	[DrawTicks]
	public float DialogueBaseCharsPerSecond { get; set; } = 25f;

	[Label("希娅对话速度倍率")]
	[Tooltip("只作用于“女主（希娅）”对话：最终速度 = 基础速度 × 倍率。\n倍率越大越快，越小越慢。")]
	[DefaultValue(0.6f)]
	[Range(0.2f, 3f)]
	[Increment(0.05f)]
	[DrawTicks]
	public float SiayDialogueSpeedMultiplier { get; set; } = 0.6f;

	[Header("MissionUI")]
	[Label("任务界面初始水平位置")]
	[Tooltip("任务 UI 第一次打开时，面板默认出现在屏幕的左/中/右。\n如果你拖动过面板，则以你拖动的位置为准。")]
	[DefaultValue(MissionPanelInitialHorizontalAnchor.Center)]
	public MissionPanelInitialHorizontalAnchor MissionPanelInitialAnchor { get; set; } = MissionPanelInitialHorizontalAnchor.Center;

	[Label("任务界面边距")]
	[Tooltip("当任务界面初始位置设置为左/右时，距离屏幕边缘的留白（像素）。")]
	[DefaultValue(40f)]
	[Range(0f, 200f)]
	[Increment(2f)]
	[DrawTicks]
	public float MissionPanelScreenMarginPixels { get; set; } = 40f;

	[Label("接取任务提示音效")]
	[Tooltip("左侧任务提示条（MissionPrompt）在“接取任务”时播放的音效预设。")]
	[DefaultValue(MissionPromptSoundPreset.Vanilla_MenuOpen)]
	public MissionPromptSoundPreset MissionPromptAcceptedSound { get; set; } = MissionPromptSoundPreset.Vanilla_MenuOpen;

	[Label("完成任务提示音效")]
	[Tooltip("左侧任务提示条（MissionPrompt）在“完成任务”时播放的音效预设。")]
	[DefaultValue(MissionPromptSoundPreset.Vanilla_Item4)]
	public MissionPromptSoundPreset MissionPromptCompletedSound { get; set; } = MissionPromptSoundPreset.Vanilla_Item4;

	[Label("提示音效音量")]
	[Tooltip("接取/完成任务提示音效的总音量倍率。")]
	[DefaultValue(0.9f)]
	[Range(0f, 1.5f)]
	[Increment(0.05f)]
	[DrawTicks]
	public float MissionPromptSoundVolume { get; set; } = 0.9f;
}
