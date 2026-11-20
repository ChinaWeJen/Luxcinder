using System;
using System.Collections.Generic;
using Luxcinder.Content.MainDialogueSystem.UI.Portraits;
using Luxcinder.Functions.UI.Components;
using Luxcinder.Functions.UI.Core;
using Luxcinder.Functions.UI.Layout;
using Luxcinder.Functions.Features.GloomMessenger;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria.GameContent;
using Terraria.ModLoader;
using Terraria.UI;
using Terraria.UI.Chat;

namespace Luxcinder.Content.MainDialogueSystem.UI;

public partial class DialogueUIState
{
    private LuxUIImage _referenceAvatarFrame;
    private string _referenceAvatarFramePath;
    private bool _referenceCompositionActive;
    private readonly DialogueHorizontalSlide _missionPopupSlide = new();
    private float _optionsEntranceElapsed;
    private DialogueCompositionRect _referenceOptionReturnSlot;
    private readonly List<DialogueCompositionRect> _optionCompositionBounds = new();
    private readonly Dictionary<LuxUIText, (string Text, float Width, float Height, float Preferred, float Scale)> _compositionTextFits = new();
    private (DialogueReferenceComposition Reference, string Text, float Maximum, float Preferred,
        DialogueReferenceComposition Result) _expandedComposition;

    private sealed class DialogueOptionsContainer : LuxUIVerticalAlign
    {
        public bool UseReferencePositions { get; set; }

        protected override float ResolveHeight(CalculatedStyle dimensions) => UseReferencePositions
            ? Height.Pixels
            : base.ResolveHeight(dimensions);

        public override void RecalculateChildren()
        {
            if (!UseReferencePositions)
            {
                base.RecalculateChildren();
                return;
            }
            foreach (LuxUIContainer child in Children)
                child.Recalculate();
        }
    }

    private static void SetBounds(LuxUIContainer element, DialogueCompositionRect bounds)
    {
        element.Left.Set(bounds.X, 0f);
        element.Top.Set(bounds.Y, 0f);
        element.Width.Set(bounds.Width, 0f);
        element.Height.Set(bounds.Height, 0f);
        element.Width.SetAuto(false);
        element.Height.SetAuto(false);
    }

    private void UpdateReferenceComposition(DialogueLayoutStyle style, DialogueHeaderStyle header, float dt)
    {
        if (!_referenceCompositionActive)
        {
            _referenceCompositionActive = true;
            // Authored compositions replace the legacy history panels as well as the main dialogue skin.
            _historyView?.Clear();
            _historyContainer.Visible = false;
            // The shared exit sits underneath the dialogue panel throughout the extraction.
            Children.Remove(_optionsSizer);
            Children.Insert(Children.IndexOf(_dialoguePanelMotion), _optionsSizer);
            Children.Remove(_avatarClip);
            Children.Insert(Children.IndexOf(_nameplateMotion) + 1, _avatarClip);
        }
        DialogueReferenceComposition reference = style.ReferenceComposition;
        CalculatedStyle viewport = LuxUI.ActiveInstance.GetDimensions();
        DialogueCompositionTransform transform = reference.FitToScreen(viewport.Width, viewport.Height, _currentOptions.Count,
            style.CompositionScale, style.CompositionOffset.X, style.CompositionOffset.Y);
        float scale = transform.Scale;
        float targetOffset = 0f;
        if (GloomMessengerSystem.TryGetMissionPopupBounds(out Rectangle popup))
        {
            float uiScale = LuxUI.ActiveInstance.ScaleFactor;
            var popupBounds = new DialogueCompositionRect(popup.X / uiScale, popup.Y / uiScale,
                popup.Width / uiScale, popup.Height / uiScale);
            var bounds = transform.Map(reference.GetVisibleBounds(Math.Max(reference.Options.Length, _currentOptions.Count)));
            targetOffset = DialogueHorizontalSlide.GetTargetOffset(bounds, popupBounds, viewport.Width);
        }
        _missionPopupSlide.Update(targetOffset, dt);
        // Reserve the full travel before stretching long paragraphs; never scale the speaker to make space.
        var reservedTransform = transform with { X = transform.X + Math.Max(targetOffset, _missionPopupSlide.Offset) };
        float maximumExtension = reference.GetMaximumPanelExtension(reservedTransform, viewport.Width, _currentOptions.Count);
        reference = ExpandCompositionForText(reference, maximumExtension, style.DialogueTextScale);
        transform = transform with { X = transform.X + _missionPopupSlide.Offset };
        var visibleBounds = transform.Map(reference.GetVisibleBounds(Math.Max(reference.Options.Length, _currentOptions.Count)));
        float pullX = Math.Clamp(_elasticDrag.Offset.X, Math.Min(0f, 8f - visibleBounds.X),
            Math.Max(0f, viewport.Width - 8f - visibleBounds.Right));
        float pullY = Math.Clamp(_elasticDrag.Offset.Y, Math.Min(0f, 8f - visibleBounds.Y),
            Math.Max(0f, viewport.Height - 8f - visibleBounds.Bottom));
        transform = transform with { X = transform.X + pullX, Y = transform.Y + pullY };
        DialogueIdleFrame idle = style.AnimateEntryMotion && _entryFrame.IsComplete
            ? DialogueIdleAnimation.Sample(_nameplateBreathElapsed)
            : default;
        DialogueCompositionRect panel = OffsetBounds(transform.Map(reference.Panel), idle.Panel);

        _panel.ScaleTextureToFit = true;
        _panel.HorizontalStretchEndCapPixels = reference.Panel.Width > style.ReferenceComposition.Panel.Width
            ? DialogueReferenceComposition.PanelStretchEndCapPixels : 0;
        _panel.HitTestTextureAlpha = true;
        _panel.SetPadding(0f);
        SetBounds(_panel, panel);
        _panel.OverflowHidden = false;
        _dialoguePanelMotion.Pivot = new Vector2(panel.X, panel.Y + panel.Height * 0.5f);
        _dialoguePanelMotion.Rotation = (style.AnimateEntryMotion ? _entryFrame.PanelRotation : 0f) + idle.PanelRotation;
        _panel.HitTestRotation = _dialoguePanelMotion.Rotation;
        _panel.HitTestPivot = _dialoguePanelMotion.Pivot;

        DialogueCompositionRect body = OffsetBounds(transform.Map(reference.BodyText), idle.Panel);
        SetBounds(_contentContainer, body with { X = body.X - panel.X, Y = body.Y - panel.Y });
        _dialogueTextSizer.MarginTop = 0f;
        _dialogueTextSizer.MarginLeft = 0f;
        _dialogueTextSizer.MarginRight = 0f;
        SetBounds(_dialogueTextSizer, new DialogueCompositionRect(0f, 0f, body.Width, body.Height));
        // The fitted paragraph rises along the panel; an axis-aligned text scissor would cut it off.
        _dialogueTextSizer.OverflowHidden = false;
        _dialogueText.TextRotation = MathHelper.ToRadians(reference.BodyTextRotationDegrees);
        _dialogueText.SizeToTypewriterVisibleText = false;
        _dialogueText.TextScale = FitCompositionText(_dialogueText, _typewriter.Text, body.Width, body.Height,
            DialogueFontSystem.BodyScale * scale * style.DialogueTextScale) * DialogueTextSizing.BodyScaleMultiplier;

        DialogueCompositionRect portrait = OffsetBounds(transform.Map(reference.Portrait), idle.Avatar);
        if (style.AnimateEntryMotion)
            portrait = portrait with { X = portrait.X + MathF.Round(_entryFrame.AvatarOffsetX * scale) };
        DialogueCompositionRect frame = OffsetBounds(transform.Map(reference.AvatarFrame), idle.Avatar);
        float frameSlide = style.AnimateEntryMotion ? MathF.Round(_entryFrame.FrameOffsetX * scale) : 0f;
        float groupX = Math.Min(portrait.X, frame.X + frameSlide);
        float groupY = Math.Min(portrait.Y, frame.Y);
        float groupWidth = Math.Max(portrait.Right, frame.Right + frameSlide) - groupX;
        float groupHeight = Math.Max(portrait.Bottom, frame.Bottom) - groupY;
        SetBounds(_avatarClip, new DialogueCompositionRect(groupX, groupY, groupWidth, groupHeight));
        _avatarClip.OverflowHidden = false;
        SetBounds(_legacyAvatar, portrait with { X = portrait.X - groupX, Y = portrait.Y - groupY });
        SetBounds(_layeredAvatar, portrait with { X = portrait.X - groupX, Y = portrait.Y - groupY });
        _layeredAvatar.UseExactBounds = true;
        SetBounds(_referenceAvatarFrame, frame with { X = frame.X + frameSlide - groupX, Y = frame.Y - groupY });
        if (_referenceAvatarFramePath != reference.AvatarFrameTexturePath)
        {
            _referenceAvatarFrame.SetImage(ModContent.Request<Texture2D>(reference.AvatarFrameTexturePath));
            _referenceAvatarFramePath = reference.AvatarFrameTexturePath;
        }
        _referenceAvatarFrame.Visible = true;

        DialogueCompositionRect nameplate = transform.Map(reference.Nameplate);
        float nameOffsetX = (style.AnimateEntryMotion ? MathF.Round(_entryFrame.NameplateOffsetX * scale) : 0f) + idle.Nameplate.X;
        float nameOffsetY = (style.AnimateEntryMotion ? MathF.Round(_entryFrame.NameplateOffsetY * scale) : 0f) + idle.Nameplate.Y;
        NameplateBreathFrame breath = style.AnimateEntryMotion && _entryFrame.IsComplete
            ? DialogueEntranceAnimation.SampleNameplateBreath(_nameplateBreathElapsed)
            : default;
        // Keep the lower-right corner anchored while the pixel-sized breathing changes the texture size.
        nameplate = nameplate with
        {
            X = nameplate.X + nameOffsetX - breath.WidthDeltaPixels,
            Y = nameplate.Y + nameOffsetY - breath.HeightDeltaPixels + breath.VerticalOffsetPixels,
            Width = nameplate.Width + breath.WidthDeltaPixels,
            Height = nameplate.Height + breath.HeightDeltaPixels,
        };
        if (_nameplateDecorationPath != header.NameplateDecorationTexturePath)
        {
            _nameplateDecoration.SetImage(ModContent.Request<Texture2D>(header.NameplateDecorationTexturePath));
            _nameplateDecorationPath = header.NameplateDecorationTexturePath;
        }
        SetBounds(_nameplateDecoration, nameplate);
        _nameplateDecoration.Visible = style.ShowNameplate;
        _nameplateDecoration.AllowResizingDimensions = false;
        DialogueCompositionRect name = transform.Map(reference.NameText);
        _npcNameText.Visible = style.ShowNameplate;
        _npcNameText.TextRotation = MathHelper.ToRadians(reference.NameTextRotationDegrees);
        _npcNameText.TextScale = FitCompositionText(_npcNameText, _npcNameText.Text, name.Width,
            name.Height * DialogueTextSizing.NameScaleMultiplier, DialogueFontSystem.NameScale * scale);
        _npcNameText.ApplyTextOrigin = true;
        _npcNameText.TextOriginX = 0.5f;
        _npcNameText.TextOriginY = 0.5f;
        _npcNameText.Left.Set(name.X + name.Width * 0.5f + nameOffsetX, 0f);
        _npcNameText.Top.Set(name.Y + name.Height * 0.5f + nameOffsetY + breath.VerticalOffsetPixels, 0f);
        _nameplateMotion.Pivot = new Vector2(nameplate.Right, nameplate.Bottom);
        _nameplateMotion.Rotation = (style.AnimateEntryMotion ? _entryFrame.NameplateRotation : 0f) + idle.NameplateRotation;

        _optionsContainer.UseReferencePositions = true;
        _optionsEntranceElapsed = _optionsVisible
            ? _optionsEntranceElapsed + Math.Max(0f, dt)
            : 0f;
        _optionCompositionBounds.Clear();
        DialogueCompositionRect anchor = reference.GetOption(Math.Max(0, _optionUIRefs.Count - 1), _optionUIRefs.Count);
        _referenceOptionReturnSlot = OffsetBounds(transform.Map(anchor with { X = anchor.X - anchor.Width * 1.35f }), idle.Panel);
        float left = float.MaxValue, top = float.MaxValue, right = 0f, bottom = 0f;
        for (int i = 0; i < _optionUIRefs.Count; i++)
        {
            DialogueOptionEntranceFrame entrance = DialogueOptionEntranceAnimation.Sample(_optionsEntranceElapsed, i, _optionUIRefs.Count);
            DialogueCompositionRect finalSlot = reference.GetOption(i, _optionUIRefs.Count);
            DialogueCompositionRect slot = transform.Map(finalSlot with
            {
                X = anchor.X + entrance.HorizontalOffsetInWidths * anchor.Width + reference.OptionStepX * entrance.StackDepth,
                Y = anchor.Y + reference.OptionStepY * entrance.StackDepth,
            });
            DialogueFloatOffset optionFloat = style.AnimateEntryMotion && _entryFrame.IsComplete
                ? DialogueIdleAnimation.SampleOption(_nameplateBreathElapsed, i,
                    _optionsEntranceElapsed - DialogueOptionEntranceAnimation.Duration(_optionUIRefs.Count))
                : default;
            slot = OffsetBounds(slot, optionFloat);
            _optionCompositionBounds.Add(slot);
            _optionUIRefs[i].EntranceAlpha = entrance.Alpha;
            _optionUIRefs[i].EntranceInteractable = entrance.CanInteract;
            _optionUIRefs[i].Container.Visible = _optionsVisible && entrance.HasStarted;
            left = Math.Min(left, slot.X);
            top = Math.Min(top, slot.Y);
            right = Math.Max(right, slot.Right);
            bottom = Math.Max(bottom, slot.Bottom);
        }
        if (_optionUIRefs.Count == 0)
            left = top = right = bottom = 0f;
        _optionsSizer.MarginTop = 0f;
        SetBounds(_optionsSizer, new DialogueCompositionRect(left, top, right - left, bottom - top));
        SetBounds(_optionsContainer, new DialogueCompositionRect(0f, 0f, right - left, bottom - top));
        for (int i = 0; i < _optionUIRefs.Count; i++)
        {
            OptionUIRefs option = _optionUIRefs[i];
            DialogueCompositionRect slot = _optionCompositionBounds[i];
            option.Container.SetPadding(0f);
            option.Container.MarginTop = 0f;
            SetBounds(option.Container, slot with { X = slot.X - left, Y = slot.Y - top });
            if (option.Container is DialogueOptionPanel optionPanel)
            {
                optionPanel.FixedHeight = slot.Height;
                optionPanel.ScaleTextureToFit = true;
                optionPanel.HitTestTextureAlpha = true;
            }
            option.Icon.Visible = false;
            option.Text.Left.Set(slot.Width * 0.5f, 0f);
            option.Text.Top.Set(slot.Height * 0.5f, 0f);
            option.Text.Width.Set(slot.Width * 0.54f, 0f);
            option.Text.ApplyTextOrigin = true;
            option.Text.TextOriginX = 0.5f;
            option.Text.TextOriginY = 0.5f;
            option.Text.TextScale = FitCompositionText(option.Text, option.Text.Text, slot.Width * 0.54f, slot.Height * 0.66f,
                DialogueFontSystem.CaptionScale * scale * style.OptionTextScale);
        }

        _avatarEmoteIcon.Left.Set(portrait.Right - portrait.Width * 0.14f, 0f);
        _avatarEmoteIcon.Top.Set(portrait.Y - portrait.Height * 0.03f, 0f);
        _avatarEmoteIcon.TargetSizePixels = Math.Min(portrait.Width, portrait.Height) * EmoteIconSizePercentOfAvatar * EmoteIconScaleMultiplier;
        _avatarEmoteIcon.DriftPixels = new Vector2(portrait.Width * 0.22f, -portrait.Height * 0.28f);
        _avatarPopupText.Left.Set(portrait.X + portrait.Width * 0.78f, 0f);
        _avatarPopupText.Top.Set(portrait.Y + 10f * scale, 0f);
    }

    private static DialogueCompositionRect OffsetBounds(DialogueCompositionRect rect, DialogueFloatOffset offset)
        => rect with { X = rect.X + offset.X, Y = rect.Y + offset.Y };

    private void RestoreFlowComposition()
    {
        if (!_referenceCompositionActive)
            return;
        _referenceCompositionActive = false;
        _historyContainer.Visible = true;
        _elasticDrag.Reset();
        _panel.HorizontalStretchEndCapPixels = 0;
        _expandedComposition = default;
        Children.Remove(_avatarClip);
        Children.Insert(Children.IndexOf(_historyContainer), _avatarClip);
        _layoutInsetsInitialized = false;
        _contentContainer.Left.Set(0f, 0f);
        _contentContainer.Top.Set(0f, 0f);
        _contentContainer.Width.Set(0f, 1f);
        _contentContainer.Height.SetAuto(true);
        _dialogueText.TextScale = DialogueFontSystem.UiScale;
        _dialogueText.TextRotation = 0f;
        _dialogueTextSizer.OverflowHidden = true;
        _npcNameText.TextScale = DialogueFontSystem.UiScale;
        _npcNameText.TextRotation = 0f;
        _optionsContainer.Width.Set(0f, 1f);
        _optionsContainer.Height.SetAuto(true);
        _optionsSizer.Left.Set(0f, 0f);
        _optionsSizer.Top.Set(0f, 0f);
        _optionsSizer.Width.Set(0f, 1f);
        _optionsSizer.Height.SetAuto(true);
        _optionsEntranceElapsed = 0f;
        foreach (OptionUIRefs option in _optionUIRefs)
        {
            option.EntranceAlpha = 1f;
            option.EntranceInteractable = true;
        }
        if (_optionsDetached)
        {
            Children.Remove(_optionsSizer);
            Children.Add(_optionsSizer);
        }
    }

    private DialogueReferenceComposition ExpandCompositionForText(DialogueReferenceComposition reference,
        float maximumExtension, float textScale)
    {
        string text = _typewriter.Text;
        float preferred = DialogueFontSystem.BodyScale * textScale * 0.85f;
        if (ReferenceEquals(_expandedComposition.Reference, reference) && _expandedComposition.Text == text &&
            _expandedComposition.Maximum == maximumExtension && _expandedComposition.Preferred == preferred)
            return _expandedComposition.Result;
        var font = _dialogueText.CustomFont ?? FontAssets.MouseText.Value;
        float extension = DialogueTextSizing.FindPanelExtension(maximumExtension, extra =>
        {
            string wrapped = font.CreateWrappedText(text, (reference.BodyText.Width + extra) / preferred);
            Vector2 measured = ChatManager.GetStringSize(font, wrapped, Vector2.One) * preferred;
            return measured.X <= reference.BodyText.Width + extra && measured.Y <= reference.BodyText.Height;
        });
        DialogueReferenceComposition result = reference.WithPanelExtension(extension);
        _expandedComposition = (reference, text, maximumExtension, preferred, result);
        return result;
    }

    private float FitCompositionText(LuxUIText element, string text, float width, float height, float preferredScale)
    {
        if (_compositionTextFits.TryGetValue(element, out var fit) && fit.Text == text && fit.Width == width &&
            fit.Height == height && fit.Preferred == preferredScale)
            return fit.Scale;

        var font = element.CustomFont ?? FontAssets.MouseText.Value;
        float scale = DialogueTextSizing.Fit(preferredScale, candidate =>
        {
            string wrapped = element.TextLayout == TextLayout.Inline
                ? text ?? ""
                : font.CreateWrappedText(text ?? "", Math.Max(1f, width / candidate));
            Vector2 measured = ChatManager.GetStringSize(font, wrapped, Vector2.One) * candidate;
            return measured.X <= width && measured.Y <= height;
        });
        _compositionTextFits[element] = (text, width, height, preferredScale, scale);
        return scale;
    }
}
