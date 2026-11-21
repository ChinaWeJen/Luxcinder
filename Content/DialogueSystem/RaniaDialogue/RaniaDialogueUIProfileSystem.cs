#nullable enable
using System;
using System.Text.Json;
using Luxcinder.Configs;
using Luxcinder.Content.MainDialogueSystem.UI;
using Luxcinder.Content.MainDialogueSystem.UI.Avatars;
using Luxcinder.Content.MainDialogueSystem.UI.Portraits;
using Luxcinder.Content.MainDialogueSystem.UI.Typewriter;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using RaniaNpc = Luxcinder.Content.NPCs.TownNPCs.Rania.Rania;

namespace Luxcinder.Content.DialogueSystem.RaniaDialogue;

public sealed class RaniaDialogueUIProfileSystem : ModSystem
{
    private const string TypewriterSoundSetId = nameof(RaniaNpc);
    private const string DialogueFolderMarker = "/" + RaniaStoryFlow.DialoguePath;

    private const int PortraitFrameWidth = 184;
    private const int PortraitFrameHeight = 240;
    private const int PortraitColumns = 1;
    private const int PortraitFrameCount = 1;
    private const int PortraitFrameTime = 1;
    private static DialogueReferenceComposition? _referenceComposition;

    private static readonly DialogueTypewriterSettings TypewriterSettings = new(
        speedMultiplierProvider: () => LuxcinderClientConfig.Instance?.RaniaDialogueSpeedMultiplier ?? 0.6f,
        speedScale: 0.8f,
        enablePunctuationPauses: true,
        commaPauseSeconds: 0.14f,
        ellipsisPauseSeconds: 0.26f,
        commaSlowCharacters: 4,
        commaSlowSpeedScale: 0.6f,
        sentenceEndSlowCharacters: 4,
        sentenceEndSlowSpeedScale: 0.65f);

    private static DialogueLayoutStyle BuildLayoutStyle()
    {
        var cfg = LuxcinderClientConfig.Instance;
        return new DialogueLayoutStyle(
            useFixedScreenComposition: true,
            showNameplate: true,
            showNextStepPrompt: false,
            animatePanelToTypewriterText: false,
            animateEntryMotion: true,
            optionPanelTexturePath: RaniaAssetPaths.OptionBox,
            optionPanelsToRight: true,
            showOptionTopicIcon: false,
            centerOptionText: true,
            referenceComposition: _referenceComposition,
            compositionScale: cfg?.RaniaCompositionScale ?? 1f,
            compositionOffset: new Vector2(cfg?.RaniaCompositionOffsetX ?? 0f, cfg?.RaniaCompositionOffsetY ?? 0f));
    }

    public override void Load()
    {
        _referenceComposition = JsonSerializer.Deserialize<DialogueReferenceComposition>(
            Mod.GetFileBytes("Content/DialogueSystem/RaniaDialogue/Assets/UI/Composition.json"))
            ?? throw new InvalidOperationException("Rania dialogue composition is missing.");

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
                nameplateDecorationTexturePath: RaniaAssetPaths.NameBar,
                nameplateTextColor: Color.White,
                enableOptionPromptSound: true),
            avatarStyleResolver: ResolveAvatarStyle,
            typewriterKind: DialogueTypewriterKind.Protagonist,
            typewriterSoundSetId: TypewriterSoundSetId,
            typewriterSettings: TypewriterSettings,
            layoutStyleResolver: BuildLayoutStyle,
            layoutEditStrategy: RaniaDialogueLayoutEditor.Instance,
            allowGameplayActionsResolver: () => LuxcinderClientConfig.Instance?.RaniaEnableDrag == true,
            dialoguePanelTexturePath: RaniaAssetPaths.DialogueBox,
            useCenterStretchPanel: false,
            priority: 100
        ));
    }

    public override void Unload()
    {
        _referenceComposition = null;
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
        bool facialExpression = avatarKey?.StartsWith("Face.", StringComparison.OrdinalIgnoreCase) == true;
        if (!string.IsNullOrWhiteSpace(avatarKey) &&
            !facialExpression &&
            !string.Equals(avatarKey, "FullBody", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(avatarKey, "Stranger", StringComparison.OrdinalIgnoreCase))
            return null;

        return new DialogueAvatarStyle(
            idleSpriteSheetTexturePath: RaniaAssetPaths.FullBodyPortrait,
            frameWidth: PortraitFrameWidth,
            frameHeight: PortraitFrameHeight,
            spriteSheetColumns: PortraitColumns,
            frameCount: PortraitFrameCount,
            idleFrameTime: PortraitFrameTime,
            facialLayoutPath: RaniaAssetPaths.FacialLayout,
            facialExpression: facialExpression ? avatarKey![5..] : "Default");
    }
}
