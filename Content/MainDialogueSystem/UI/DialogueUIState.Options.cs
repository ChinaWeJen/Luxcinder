using Luxcinder.Content.MainDialogueSystem.UI.Portraits;
using Luxcinder.Functions.UI.Components;
using Luxcinder.Functions.UI.Core;
using Luxcinder.VFXLibrary.UIsEffect.Animation;
using ReLogic.Content;
using Terraria.Audio;
using Terraria.ModLoader;
using Terraria.UI;

namespace Luxcinder.Content.MainDialogueSystem.UI;

public partial class DialogueUIState
{
    private const float OptionsFadeInDuration = 0.12f;
    private const float OptionsFadeOutDuration = 0.08f;
    private const float OptionsInteractableFadeThreshold = 0.5f;

    private const float OptionHoverTransitionDuration = 0.08f;
    private const float OptionHoverTextShiftPixels = 6f;

    private static readonly Color OptionHoverColor = new(154, 149, 232);

    private sealed class OptionUIRefs
    {
        public int Index;
        public LuxUIContainer Container;
        public LuxUIText Text;
        public DialogueTopicIcon Icon;
        public float HoverT;
        public float EntranceAlpha = 1f;
        public bool EntranceInteractable = true;
    }

    private sealed class DialogueOptionRow : LuxUIContainer
    {
        protected override float ResolveHeight(CalculatedStyle topMostDimensions)
        {
            float contentHeight = 0f;
            foreach (LuxUIContainer child in Children)
            {
                if (child.Visible)
                    contentHeight = Math.Max(contentHeight, child.ResolvedOuterHeight);
            }

            float height = Math.Max(OptionHeight, contentHeight + PaddingTop + PaddingBottom);
            return height + MarginTop + MarginBottom;
        }
    }

    private sealed class DialogueOptionPanel : LuxUIPanel
    {
        public float FixedHeight { get; set; }

        public DialogueOptionPanel(Asset<Texture2D> texture) : base(texture)
        {
        }

        protected override float ResolveHeight(CalculatedStyle topMostDimensions)
        {
            if (FixedHeight > 0f)
                return FixedHeight;

            float contentHeight = 0f;
            foreach (LuxUIContainer child in Children)
            {
                if (child.Visible)
                    contentHeight = Math.Max(contentHeight, child.Top.Pixels + child.ResolvedOuterHeight);
            }

            float minHeight = MinHeight.GetValue(topMostDimensions.Height);
            float height = Math.Max(minHeight, contentHeight + PaddingTop + PaddingBottom);
            return height + MarginTop + MarginBottom;
        }
    }

    private void UpdateOptions(Core.DialogueParagraph paragraph, string language)
    {
        var availableOptions = Runtime.DialogueAPI.GetAvailableOptions();
        bool layoutModeChanged = ApplyOptionsLayoutMode(GetLayoutStyle());

        bool needsUpdate = layoutModeChanged || availableOptions.Count != _currentOptions.Count;
        if (!needsUpdate)
        {
            for (int i = 0; i < availableOptions.Count; i++)
            {
                if (availableOptions[i] != _currentOptions[i])
                {
                    needsUpdate = true;
                    break;
                }
            }
        }

        if (!needsUpdate)
            return;

        _currentOptions = new List<Core.DialogueOption>(availableOptions);
        _optionsContainer.ClearChildren();
        _compositionTextFits.Clear();
        _optionsEntranceElapsed = 0f;
        _optionUIRefs.Clear();
        _hoveredOptionIndex = -1;
        _lastPromptSoundOptionIndex = -1;

        for (int i = 0; i < _currentOptions.Count; i++)
        {
            var option = _currentOptions[i];
            string optionText = option.Text?.Get(language) ?? "";
            optionText = Runtime.DialogueTextFormatter.FormatForDisplay(optionText);
            int capturedIndex = i;

            var optionUI = CreateOptionUI(optionText, capturedIndex);
            _optionsContainer.AddChild(optionUI);
        }

        _optionsContainer.SetVisibleRecursive(_optionsVisible);
    }

    private LuxUIContainer CreateOptionUI(string text, int index)
    {
        DialogueLayoutStyle layoutStyle = GetLayoutStyle();
        LuxUIContainer container;
        if (layoutStyle.UseDetachedOptionPanels)
        {
            var panel = new DialogueOptionPanel(ModContent.Request<Texture2D>(layoutStyle.OptionPanelTexturePath!, AssetRequestMode.AsyncLoad))
            {
                UseCenterStretch = true,
                CenterStretchPixels = layoutStyle.OptionPanelStretchPixels,
                AssetScale = layoutStyle.OptionPanelAssetScale,
                HorizontalEndCapPixels = layoutStyle.OptionPanelHorizontalEndCapPixels,
            };
            panel.PaddingLeft = layoutStyle.OptionPanelHorizontalPadding;
            panel.PaddingRight = layoutStyle.OptionPanelHorizontalPadding;
            panel.PaddingTop = layoutStyle.OptionPanelVerticalPadding;
            panel.PaddingBottom = layoutStyle.OptionPanelVerticalPadding;
            panel.MinHeight.Set(layoutStyle.OptionPanelMinHeight, 0f);
            container = panel;
        }
        else
        {
            container = new DialogueOptionRow();
        }

        container.Width.Set(0, 1f);
        container.Height.SetAuto(true);
        container.MarginTop = index > 0
            ? (layoutStyle.UseDetachedOptionPanels ? layoutStyle.OptionPanelSpacing : OptionSpacing)
            : 0f;

        var topicIcon = new DialogueTopicIcon(_textureTopicNotSelected, _textureTopicSelected);
        topicIcon.IgnoresMouseInteraction = true;
        topicIcon.Visible = layoutStyle.ShowOptionTopicIcon;
        if (layoutStyle.UseDetachedOptionPanels)
            topicIcon.Top.Set(0f, 0f);
        else if (_textureTopicNotSelected?.Value != null)
            topicIcon.Top.Set(-_textureTopicNotSelected.Value.Height + TopicIconNudgeDownPixels, 0f);
        else
            topicIcon.Top.Set(0f, 0f);
        topicIcon.MarginRight = 8f;
        container.AddChild(topicIcon);

        var textUI = new LuxUIText(text)
        {
            CustomFont = DialogueFontSystem.Font,
            TextScale = DialogueFontSystem.UiScale,
            SamplerStateOverride = DialogueFontSystem.TextSampler,
        };
        textUI.IgnoresMouseInteraction = true;
        textUI.TextLayout = TextLayout.AutoWrap;
        textUI.TextColor = Color.White;
        if (layoutStyle.UseDetachedOptionPanels)
            textUI.Top.Set(4f, 0f);
        float textOffset = layoutStyle.ShowOptionTopicIcon
            ? (_textureTopicNotSelected?.Value?.Width ?? 0f) + 8f
            : 0f;
        textUI.Left.Set(textOffset, 0f);
        textUI.Width.Set(-textOffset, 1f);
        if (layoutStyle.CenterOptionText)
        {
            textUI.Top.Set(0f, 0.5f);
            textUI.ApplyTextOrigin = true;
            textUI.TextOriginX = 0.5f;
            textUI.TextOriginY = 0.5f;
        }
        container.AddChild(textUI);

        container.OnLeftClick += (evt, elem) =>
        {
            if (_isDragging || _fadeOutRequested)
                return;
            _selectedOption = index;
        };
        _optionUIRefs.Add(new OptionUIRefs
        {
            Index = index,
            Container = container,
            Text = textUI,
            Icon = topicIcon,
            HoverT = 0f,
        });

        return container;
    }

    private bool ApplyOptionsLayoutMode(DialogueLayoutStyle layoutStyle)
    {
        bool shouldDetach = layoutStyle.UseDetachedOptionPanels;
        if (_optionsDetached == shouldDetach)
            return false;

        if (shouldDetach)
        {
            _contentContainer.RemoveChild(_optionsSizer);
            base.AddChild(_optionsSizer);
        }
        else
        {
            base.RemoveChild(_optionsSizer);
            _contentContainer.AddChild(_optionsSizer);
        }

        _optionsDetached = shouldDetach;
        _panelWidthInitialized = false;
        return true;
    }

    private bool ShouldPlayOptionPromptSound()
    {
        NPC npc = GetCurrentDialogueNpc();
        if (npc == null)
            return false;

        string scriptSourcePath = GetCurrentScriptSourcePath();
        return PortraitResolver.ShouldPlayOptionPromptSound(npc, scriptSourcePath);
    }

    private void TryPlayOptionPromptSound(int index)
    {
        if (!ShouldPlayOptionPromptSound())
            return;

        if (_lastPromptSoundOptionIndex == index)
            return;

        _lastPromptSoundOptionIndex = index;
        SoundEngine.PlaySound(OptionPromptSound with
        {
            Volume = 0.6f,
            Pitch = Main.rand.NextFloat(-0.03f, 0.03f),
        });
    }

    private void UpdateHoveredOption()
    {
        bool optionsInteractable = (!_useEntryAnimation || _entryFrame.IsComplete) &&
            IsTypingComplete && _optionsVisible && _optionsFadeProgress >= OptionsInteractableFadeThreshold;
        if (!optionsInteractable)
        {
            _hoveredOptionIndex = -1;
            _lastPromptSoundOptionIndex = -1;
            return;
        }

        Vector2 mouse = LuxUI.ActiveInstance.MousePosition;

        int hovered = -1;
        for (int i = 0; i < _optionUIRefs.Count; i++)
        {
            if (_optionUIRefs[i].EntranceInteractable && _optionUIRefs[i].Container.Visible && _optionUIRefs[i].Container.ContainsPoint(mouse))
            {
                hovered = _optionUIRefs[i].Index;
                break;
            }
        }

        if (hovered == _hoveredOptionIndex)
            return;

        _hoveredOptionIndex = hovered;
        if (_hoveredOptionIndex == -1)
        {
            _lastPromptSoundOptionIndex = -1;
            return;
        }

        TryPlayOptionPromptSound(_hoveredOptionIndex);
    }

    private void UpdateOptionsReveal(float dt)
    {
        bool shouldShow = (!_useEntryAnimation || _entryFrame.IsComplete) &&
            IsTypingComplete && _currentOptions.Count > 0;

        if (shouldShow)
        {
            if (!_optionsVisible)
            {
                _optionsVisible = true;
                _optionsFadeProgress = 0f;
                _optionsContainer.SetVisibleRecursive(true);
            }

            _optionsFadeProgress = OptionsFadeInDuration <= 0f
                ? 1f
                : Math.Min(1f, _optionsFadeProgress + dt / OptionsFadeInDuration);
        }
        else
        {
            if (_optionsVisible)
            {
                _optionsFadeProgress = OptionsFadeOutDuration <= 0f
                    ? 0f
                    : Math.Max(0f, _optionsFadeProgress - dt / OptionsFadeOutDuration);

                if (_optionsFadeProgress <= 0f)
                {
                    _optionsFadeProgress = 0f;
                    _optionsVisible = false;
                    _optionsContainer.SetVisibleRecursive(false);
                }
            }
            else
            {
                _optionsFadeProgress = 0f;
            }
        }

        bool interactable = (!_useEntryAnimation || _entryFrame.IsComplete) &&
            IsTypingComplete && _optionsVisible && _optionsFadeProgress >= OptionsInteractableFadeThreshold;
        for (int i = 0; i < _optionUIRefs.Count; i++)
        {
            _optionUIRefs[i].Container.IgnoresMouseInteraction = !interactable || !_optionUIRefs[i].EntranceInteractable;
        }
    }

    private void UpdateOptionHoverAnimation(float dt)
    {
        float maxDelta = OptionHoverTransitionDuration <= 0f ? 1f : MathHelper.Clamp(dt / OptionHoverTransitionDuration, 0f, 1f);

        for (int i = 0; i < _optionUIRefs.Count; i++)
        {
            var option = _optionUIRefs[i];
            float target = option.Index == _hoveredOptionIndex ? 1f : 0f;
            option.HoverT = MoveTowards(option.HoverT, target, maxDelta);

            float eased = UIEasing.SmootherStep(option.HoverT);
            option.Text.GfxOffset = new Vector2(MathF.Round(OptionHoverTextShiftPixels * eased), 0f);
            option.Icon.SelectedLerp = eased;
        }
    }
}
