#nullable enable
using System;
using Luxcinder.Configs;
using Luxcinder.Functions.Features.Dialogue.UI;
using Luxcinder.Functions.Features.Dialogue.UI.Avatars;
using Luxcinder.Functions.Features.Dialogue.UI.Portraits;
using Luxcinder.Functions.Features.Dialogue.UI.Typewriter;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using RaniaNpc = Luxcinder.Content.NPCs.TownNPCs.Rania.Rania;

namespace Luxcinder.Content.NPCs.TownNPCs.Rania.UI;

public sealed class RaniaDialogueUIProfileSystem : ModSystem
{
    private const string TypewriterSoundSetId = nameof(RaniaNpc);
    private const string DialogueFolderMarker = "/Content/NPCs/TownNPCs/Rania/Dialogues/";

    private const int PortraitFrameWidth = 114;
    private const int PortraitFrameHeight = 258;
    private const int PortraitColumns = 7;
    private const int PortraitFrameCount = 40;
    private const int PortraitFrameTime = 3;
    private const float UiPixelScale = 1f;

    private static readonly DialogueTypewriterSettings TypewriterSettings = new(
        speedMultiplierProvider: () => LuxcinderClientConfig.Instance?.RaniaDialogueSpeedMultiplier ?? 0.6f,
        speedScale: 0.8f,
        enablePunctuationPauses: true,
        commaPauseSeconds: 0.14f,
        ellipsisPauseSeconds: 0.26f,
        commaSlowCharacters: 4,
        commaSlowSpeedScale: 0.6f);

    private static DialogueLayoutStyle BuildLayoutStyle()
    {
        var cfg = LuxcinderClientConfig.Instance;
        return new DialogueLayoutStyle(
            useFixedScreenComposition: true,
            showNameplate: false,
            showNextStepPrompt: false,
            panelLeftScreenPercent: cfg?.RaniaPanelLeft ?? 0.42f,
            panelTopScreenPercent: cfg?.RaniaPanelTop ?? 0.58f,
            panelWidthScreenPercent: cfg?.RaniaPanelWidth ?? 0.34f,
            panelMinWidth: cfg?.RaniaPanelMinWidth ?? 80f,
            panelMaxWidth: cfg?.RaniaPanelMaxWidth ?? 520f,
            panelPadding: cfg?.RaniaPanelPadding ?? 12f,
            panelAssetScale: UiPixelScale * (cfg?.RaniaDialoguePanelScale ?? 1f),
            panelHorizontalEndCapPixels: 40,
            dialogueMinimumLines: 1,
            animatePanelToTypewriterText: true,
            panelTypewriterLookaheadTextElements: 1,
            panelHeightAnimationSeconds: 0.10f,
            avatarSize: new Vector2(
                (cfg?.RaniaPanelAvatarWidth ?? PortraitFrameWidth) * UiPixelScale,
                (cfg?.RaniaPanelAvatarHeight ?? PortraitFrameHeight) * UiPixelScale),
            avatarOffsetFromPanel: new Vector2(cfg?.RaniaAvatarOffsetX ?? -128f, cfg?.RaniaAvatarOffsetY ?? -100f),
            optionPanelTexturePath: DialogueAssetPaths.PlayerSelectionBox,
            optionPanelMinWidth: cfg?.RaniaOptionPanelMinWidth ?? 160f,
            optionPanelMaxWidth: cfg?.RaniaOptionPanelMaxWidth ?? 420f,
            optionPanelMinHeight: cfg?.RaniaOptionPanelMinHeight ?? 42f,
            optionPanelHorizontalPadding: 12f,
            optionPanelVerticalPadding: 6f,
            optionPanelSpacing: cfg?.RaniaOptionPanelSpacing ?? 6f,
            optionsOffsetFromPanelBottom: cfg?.RaniaOptionsOffsetFromPanelBottom ?? 12f,
            optionPanelAssetScale: UiPixelScale * (cfg?.RaniaOptionPanelScale ?? 1f),
            dialogueTextScale: cfg?.RaniaDialoguePanelScale ?? 1f,
            optionTextScale: cfg?.RaniaOptionPanelScale ?? 1f,
            optionPanelStretchPixels: 2,
            optionPanelHorizontalEndCapPixels: 12);
    }

    public override void Load()
    {
        DialogueTypewriterEngine.RegisterSounds(
            TypewriterSoundSetId,
            RaniaAssetPaths.Voice1,
            RaniaAssetPaths.Voice2);

        PortraitProfileRegistry.Register(new DialoguePortraitProfile(
            id: nameof(RaniaNpc),
            matchesDialogue: Matches,
            defaultAvatarPath: RaniaAssetPaths.DefaultPortrait,
            expressionRoot: RaniaAssetPaths.ExpressionRoot,
            headerStyle: new DialogueHeaderStyle(
                contentInsetX: 10f,
                enableOptionPromptSound: true),
            avatarStyleResolver: ResolveAvatarStyle,
            typewriterKind: DialogueTypewriterKind.Protagonist,
            typewriterSoundSetId: TypewriterSoundSetId,
            typewriterSettings: TypewriterSettings,
            layoutStyleResolver: BuildLayoutStyle,
            dialoguePanelTexturePath: DialogueAssetPaths.DialoguePanel,
            useCenterStretchPanel: true,
            priority: 100
        ));
    }

    public override void Unload()
    {
        DialogueTypewriterEngine.UnregisterSounds(TypewriterSoundSetId);
        PortraitProfileRegistry.Unregister(nameof(RaniaNpc));
    }

    private static bool Matches(NPC? npc, string? scriptSourcePath)
    {
        if (npc != null && npc.type == ModContent.NPCType<RaniaNpc>())
            return true;

        if (string.IsNullOrWhiteSpace(scriptSourcePath))
            return false;

        string normalized = scriptSourcePath.Replace('\\', '/');
        normalized = "/" + normalized.TrimStart('/');
        return normalized.Contains(DialogueFolderMarker, StringComparison.OrdinalIgnoreCase);
    }

    private static DialogueAvatarStyle? ResolveAvatarStyle(string? avatarKey)
    {
        if (!string.IsNullOrWhiteSpace(avatarKey) &&
            !string.Equals(avatarKey, "FullBody", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(avatarKey, "Stranger", StringComparison.OrdinalIgnoreCase))
            return null;

        return new DialogueAvatarStyle(
            idleSpriteSheetTexturePath: RaniaAssetPaths.FullBodyPortrait,
            frameWidth: PortraitFrameWidth,
            frameHeight: PortraitFrameHeight,
            spriteSheetColumns: PortraitColumns,
            frameCount: PortraitFrameCount,
            idleFrameTime: PortraitFrameTime);
    }
}
