using System;
using System.Linq;
using Luxcinder.Functions.UI.Components;
using Luxcinder.Functions.UI.Core;
using Microsoft.Xna.Framework;

namespace Luxcinder.Content.MainDialogueSystem.UI;

public partial class DialogueUIState
{
    private sealed record ExitOption(DialogueCompositionRect Bounds, Color PanelColor, Color TextColor,
        Color IconColor, bool Visible);

    private sealed class ReferenceExitSnapshot
    {
        public ExitOption[] Options;
        public Vector2 OptionsOrigin;
        public DialogueCompositionRect OptionReturnSlot;
        public bool HasOptions;
        public float PanelTravel;
        public float NameplateTravel;
        public float AvatarWidth;
        public Color PanelColor, BodyColor, NameplateColor, NameColor, FrameColor, LegacyColor, PortraitColor;
    }

    private ReferenceExitSnapshot _referenceExit;

    private static DialogueCompositionRect ReadBounds(LuxUIContainer element)
    {
        var bounds = element.GetDimensions();
        return new DialogueCompositionRect(bounds.X, bounds.Y, bounds.Width, bounds.Height);
    }

    private void BeginReferenceExit()
    {
        DialogueCompositionRect panel = ReadBounds(_panel);
        DialogueCompositionRect nameplate = ReadBounds(_nameplateDecoration);
        _dialoguePanelMotion.ClipLeft = panel.X - 24f;
        _nameplateMotion.ClipLeft = nameplate.X - 16f;
        ExitOption[] options = _optionUIRefs.Select(option => new ExitOption(ReadBounds(option.Container),
            option.Container is LuxUIPanel optionPanel ? optionPanel.Color : Color.White,
            option.Text.TextColor, option.Icon.Color, option.Container.Visible)).ToArray();

        // Keep the rendered pose so exit never depends on live NPC/script state.
        _referenceExit = new ReferenceExitSnapshot
        {
            Options = options,
            OptionsOrigin = _optionsContainer.GetDimensions().Position(),
            OptionReturnSlot = _referenceOptionReturnSlot,
            HasOptions = options.Any(option => option.Visible && option.PanelColor.A > 0),
            PanelTravel = DialogueExitAnimation.RetractDistance(panel, _dialoguePanelMotion.Pivot.X,
                _dialoguePanelMotion.Pivot.Y, _dialoguePanelMotion.Rotation, _dialoguePanelMotion.ClipLeft.Value),
            NameplateTravel = DialogueExitAnimation.RetractDistance(nameplate, _nameplateMotion.Pivot.X,
                _nameplateMotion.Pivot.Y, _nameplateMotion.Rotation, _nameplateMotion.ClipLeft.Value),
            AvatarWidth = _avatarClip.GetDimensions().Width,
            PanelColor = _panel.Color,
            BodyColor = _dialogueText.TextColor,
            NameplateColor = _nameplateDecoration.Color,
            NameColor = _npcNameText.TextColor,
            FrameColor = _referenceAvatarFrame.Color,
            LegacyColor = _legacyAvatar.Color,
            PortraitColor = _layeredAvatar.Color,
        };
        _dragCandidate = _isDragging = false;
        _selectedOption = -1;
        _hoveredOptionIndex = -1;
        _panel.IgnoresMouseInteraction = true;
        _dialoguePanelMotion.IgnoresMouseInteraction = true;
        foreach (OptionUIRefs option in _optionUIRefs)
            option.Container.IgnoresMouseInteraction = true;
        _nextStepButton.Visible = false;
        _avatarPopupText.Clear();
        _avatarEmoteIcon.Stop();
        _historyView?.SetAlpha(0f);
        _layeredAvatar.SetTyping(false);
    }

    private void UpdateReferenceExit(float elapsedSeconds)
    {
        ReferenceExitSnapshot snapshot = _referenceExit;
        _animTimer += float.IsFinite(elapsedSeconds) ? Math.Max(0f, elapsedSeconds) : 0f;
        DialogueExitFrame frame = DialogueExitAnimation.Sample(_animTimer, snapshot.HasOptions);

        for (int index = 0; index < snapshot.Options.Length; index++)
        {
            ExitOption start = snapshot.Options[index];
            OptionUIRefs option = _optionUIRefs[index];
            DialogueCompositionRect slot = DialogueExitAnimation.RetractOption(start.Bounds, snapshot.OptionReturnSlot,
                frame.OptionsProgress);
            SetBounds(option.Container, slot with { X = slot.X - snapshot.OptionsOrigin.X, Y = slot.Y - snapshot.OptionsOrigin.Y });
            option.Container.Visible = start.Visible && frame.OptionsProgress < 1f;
            if (option.Container is LuxUIPanel panel)
                panel.Color = start.PanelColor * frame.OptionsAlpha;
            option.Text.TextColor = start.TextColor * frame.OptionsAlpha;
            option.Icon.Color = start.IconColor * frame.OptionsAlpha;
        }

        _dialoguePanelMotion.Translation = new Vector2(-snapshot.PanelTravel * frame.PanelsProgress, 0f);
        _nameplateMotion.Translation = new Vector2(-snapshot.NameplateTravel * frame.PanelsProgress, 0f);
        _dialoguePanelMotion.Visible = _nameplateMotion.Visible = frame.PanelsProgress < 1f;
        _panel.Color = snapshot.PanelColor;
        _dialogueText.TextColor = snapshot.BodyColor;
        _nameplateDecoration.Color = snapshot.NameplateColor;
        _npcNameText.TextColor = snapshot.NameColor;

        _avatarClip.Translation = new Vector2(MathF.Round(frame.AvatarOffsetInWidths * snapshot.AvatarWidth), 0f);
        _referenceAvatarFrame.Color = snapshot.FrameColor * frame.AvatarAlpha;
        _legacyAvatar.Color = snapshot.LegacyColor * frame.AvatarAlpha;
        _layeredAvatar.Color = snapshot.PortraitColor * frame.AvatarAlpha;
        _alpha = frame.IsComplete ? 0f : 1f;
        _isAnimating = !frame.IsComplete;
    }

    private void ResetReferenceExit()
    {
        _referenceExit = null;
        if (_dialoguePanelMotion == null)
            return;
        _dialoguePanelMotion.Translation = _nameplateMotion.Translation = _avatarClip.Translation = Vector2.Zero;
        _dialoguePanelMotion.ClipLeft = _nameplateMotion.ClipLeft = _avatarClip.ClipLeft = null;
        _dialoguePanelMotion.Visible = _nameplateMotion.Visible = _avatarClip.Visible = true;
        _dialoguePanelMotion.IgnoresMouseInteraction = false;
        _panel.IgnoresMouseInteraction = false;
    }
}
