#nullable enable

using Microsoft.Xna.Framework;

namespace Luxcinder.Content.MainDialogueSystem.UI.Portraits;

public sealed class DialogueLayoutStyle
{
    public static DialogueLayoutStyle Default { get; } = new();

    public bool UseFixedScreenComposition { get; }
    public bool ShowNameplate { get; }
    public bool ShowNextStepPrompt { get; }
    public float PanelLeftScreenPercent { get; }
    public float PanelTopScreenPercent { get; }
    public float PanelWidthScreenPercent { get; }
    public float PanelMinWidth { get; }
    public float PanelMaxWidth { get; }
    public float PanelPadding { get; }
    public float PanelAssetScale { get; }
    public int PanelHorizontalEndCapPixels { get; }
    public int DialogueMinimumLines { get; }
    public bool AnimatePanelToTypewriterText { get; }
    public bool AnimateEntryMotion { get; }
    public int PanelTypewriterLookaheadTextElements { get; }
    public float PanelHeightAnimationSeconds { get; }
    public Vector2 AvatarSize { get; }
    public Vector2 AvatarOffsetFromPanel { get; }
    public string? OptionPanelTexturePath { get; }
    public bool OptionPanelsToRight { get; }
    public float DetachedOptionsOffsetX { get; }
    public bool ShowOptionTopicIcon { get; }
    public bool CenterOptionText { get; }
    public float OptionPanelMinWidth { get; }
    public float OptionPanelMaxWidth { get; }
    public float OptionPanelMinHeight { get; }
    public float OptionPanelHorizontalPadding { get; }
    public float OptionPanelVerticalPadding { get; }
    public float OptionPanelSpacing { get; }
    public float OptionsOffsetFromPanelBottom { get; }
    public float OptionPanelAssetScale { get; }
    public int OptionPanelStretchPixels { get; }
    public int OptionPanelHorizontalEndCapPixels { get; }
    public float DialogueTextScale { get; }
    public float OptionTextScale { get; }
    public DialogueReferenceComposition? ReferenceComposition { get; }
    public Vector2 CompositionOffset { get; }
    public float CompositionScale { get; }

    public bool UseDetachedOptionPanels => !string.IsNullOrWhiteSpace(OptionPanelTexturePath);

    public DialogueLayoutStyle(
        bool useFixedScreenComposition = false,
        bool showNameplate = true,
        bool showNextStepPrompt = true,
        float panelLeftScreenPercent = 0f,
        float panelTopScreenPercent = 0f,
        float panelWidthScreenPercent = 0.5f,
        float panelMinWidth = 220f,
        float panelMaxWidth = 600f,
        float panelPadding = 24f,
        float panelAssetScale = 1f,
        int panelHorizontalEndCapPixels = 0,
        int dialogueMinimumLines = 3,
        bool animatePanelToTypewriterText = false,
        int panelTypewriterLookaheadTextElements = 0,
        float panelHeightAnimationSeconds = 0.12f,
        Vector2? avatarSize = null,
        Vector2? avatarOffsetFromPanel = null,
        string? optionPanelTexturePath = null,
        float optionPanelMinWidth = 120f,
        float optionPanelMaxWidth = 420f,
        float optionPanelMinHeight = 64f,
        float optionPanelHorizontalPadding = 18f,
        float optionPanelVerticalPadding = 10f,
        float optionPanelSpacing = 10f,
        float optionsOffsetFromPanelBottom = 18f,
        float optionPanelAssetScale = 1f,
        int optionPanelStretchPixels = 2,
        int optionPanelHorizontalEndCapPixels = 0,
        float dialogueTextScale = 1f,
        float optionTextScale = 1f,
        bool optionPanelsToRight = false,
        float detachedOptionsOffsetX = 0f,
        bool showOptionTopicIcon = true,
        bool centerOptionText = false,
        bool animateEntryMotion = false,
        DialogueReferenceComposition? referenceComposition = null,
        Vector2? compositionOffset = null,
        float compositionScale = 1f)
    {
        UseFixedScreenComposition = useFixedScreenComposition;
        ShowNameplate = showNameplate;
        ShowNextStepPrompt = showNextStepPrompt;
        PanelLeftScreenPercent = MathHelper.Clamp(panelLeftScreenPercent, 0f, 1f);
        PanelTopScreenPercent = MathHelper.Clamp(panelTopScreenPercent, 0f, 1f);
        PanelWidthScreenPercent = MathHelper.Clamp(panelWidthScreenPercent, 0.05f, 1f);
        PanelMinWidth = MathHelper.Max(64f, panelMinWidth);
        PanelMaxWidth = MathHelper.Max(PanelMinWidth, panelMaxWidth);
        PanelPadding = MathHelper.Max(0f, panelPadding);
        PanelAssetScale = MathHelper.Max(0.01f, panelAssetScale);
        PanelHorizontalEndCapPixels = System.Math.Max(0, panelHorizontalEndCapPixels);
        DialogueMinimumLines = System.Math.Max(1, dialogueMinimumLines);
        AnimatePanelToTypewriterText = animatePanelToTypewriterText;
        AnimateEntryMotion = animateEntryMotion;
        ReferenceComposition = referenceComposition;
        CompositionOffset = compositionOffset ?? Vector2.Zero;
        CompositionScale = MathHelper.Max(0.01f, compositionScale);
        PanelTypewriterLookaheadTextElements = System.Math.Max(0, panelTypewriterLookaheadTextElements);
        PanelHeightAnimationSeconds = MathHelper.Max(0f, panelHeightAnimationSeconds);
        AvatarSize = avatarSize ?? new Vector2(144f);
        AvatarOffsetFromPanel = avatarOffsetFromPanel ?? Vector2.Zero;
        OptionPanelTexturePath = optionPanelTexturePath;
        OptionPanelMinWidth = MathHelper.Max(1f, optionPanelMinWidth);
        OptionPanelMaxWidth = MathHelper.Max(OptionPanelMinWidth, optionPanelMaxWidth);
        OptionPanelMinHeight = MathHelper.Max(1f, optionPanelMinHeight);
        OptionPanelHorizontalPadding = MathHelper.Max(0f, optionPanelHorizontalPadding);
        OptionPanelVerticalPadding = MathHelper.Max(0f, optionPanelVerticalPadding);
        OptionPanelSpacing = MathHelper.Max(0f, optionPanelSpacing);
        OptionsOffsetFromPanelBottom = optionsOffsetFromPanelBottom;
        OptionPanelAssetScale = MathHelper.Max(0.01f, optionPanelAssetScale);
        OptionPanelStretchPixels = System.Math.Max(1, optionPanelStretchPixels);
        OptionPanelHorizontalEndCapPixels = System.Math.Max(0, optionPanelHorizontalEndCapPixels);
        DialogueTextScale = MathHelper.Max(0.1f, dialogueTextScale);
        OptionTextScale = MathHelper.Max(0.1f, optionTextScale);
        OptionPanelsToRight = optionPanelsToRight;
        DetachedOptionsOffsetX = detachedOptionsOffsetX;
        ShowOptionTopicIcon = showOptionTopicIcon;
        CenterOptionText = centerOptionText;
    }
}
