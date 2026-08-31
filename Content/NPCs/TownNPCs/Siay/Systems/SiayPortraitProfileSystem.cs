#nullable enable
using System;
using Luxcinder.Functions.Features.Dialogue.UI;
using Luxcinder.Functions.Features.Dialogue.UI.Avatars;
using Luxcinder.Functions.Features.Dialogue.UI.Portraits;
using Luxcinder.Functions.Features.Dialogue.UI.Typewriter;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.TownNPCs.Siay;

public sealed class SiayPortraitProfileSystem : ModSystem
{
    private const string DialogueFolderMarker = "/Content/NPCs/TownNPCs/Siay/Dialogues/";

    // === 手动调参区（头像/名牌位置微调）===
    private static readonly Vector2 AvatarGroupOffsetPixels = new(-10f, 0f); // 头像框+头像整体一起偏移（例：整体左移）
    private static readonly Vector2 OuterFrameOffsetPixels = new(0f, 8f); // 仅头像外框偏移（例：外框单独下移）
    private const float NameplateGroupOffsetYPercentOfAvatar = -0.50f; // 名牌装饰+名字整体 Y 偏移（按头像尺寸百分比）
    private const float NameplateGroupOffsetYPixels = 45f; // 名牌装饰+名字整体 Y 偏移（像素，正数向下）

    // 旧版（单贴图/序列帧）头像：希娅的默认立绘是长图，这里允许“横向更宽”
    private static readonly Vector2 LegacyAvatarScale2D = new(3f, 1f); // 需求：左右宽度 x3
    private static readonly Vector2 LegacyAvatarOffsetPixels = Vector2.Zero; // 如需居中可手调：(-贴图宽度*(x-1)/2, 0)

    // 头像外框开关：false = 不绘制头像外框（AvatarOuterFrameComponents1）
    private const bool UseAvatarOuterFrame = false;

    // 女主全身立绘（RaniaCharacterImage1.png）：单帧静态全身图，尺寸不等于 128x128
    private const int FullBodyAvatarFrameWidth = 108;
    private const int FullBodyAvatarFrameHeight = 260;
    private const float FullBodyAvatarScale = 2f; // 全身图在 144x144 头像框基础上再放大 2 倍
    private static readonly Vector2 FullBodyAvatarExtraOffsetPixels = new(0f, 0f); // 全身图整体偏移微调

    public override void Load()
    {
        PortraitProfileRegistry.Register(new DialoguePortraitProfile(
            id: nameof(Siay),
            matchesDialogue: Matches,
            defaultAvatarPath: SiayAssetPaths.DefaultPortrait,
            expressionRoot: SiayAssetPaths.ExpressionRoot,
            headerStyle: new DialogueHeaderStyle(
                headerOffsetY: 30f,
                nameplateOffsetX: 20f,
                nameplateGroupOffsetYPercentOfAvatar: NameplateGroupOffsetYPercentOfAvatar,
                nameplateGroupOffsetYPixels: NameplateGroupOffsetYPixels,
                nameplateDecorationTexturePath: DialogueAssetPaths.NameFrame,
                decorationOffsetFromAvatarRightX: -20f,
                nameTextOffsetFromDecorationX: 40f,
                nameTextOffsetFromDecorationCenterY: -10f,
                contentInsetX: 18f,
                dialogueExtraTop: 8f,
                optionsExtraTop: 4f,
                enableOptionPromptSound: true,
                enableTypewriterSpeedMultiplier: true,
                enablePunctuationPauses: true),
            avatarStyleResolver: ResolveAvatarStyle,
            legacyAvatarScale2D: LegacyAvatarScale2D,
            legacyAvatarOffsetPixels: LegacyAvatarOffsetPixels,
            typewriterKind: DialogueTypewriterKind.Protagonist,
            priority: 100
        ));
    }

    public override void Unload()
    {
        PortraitProfileRegistry.Unregister(nameof(Siay));
    }

    private static bool Matches(NPC? npc, string? scriptSourcePath)
    {
        if (npc != null && npc.type == ModContent.NPCType<Siay>())
            return true;

        if (string.IsNullOrWhiteSpace(scriptSourcePath))
            return false;

        string normalized = scriptSourcePath.Replace('\\', '/');
        normalized = "/" + normalized.TrimStart('/');
        return normalized.Contains(DialogueFolderMarker, StringComparison.OrdinalIgnoreCase);
    }

    private static DialogueAvatarStyle? ResolveAvatarStyle(string? avatarKey)
    {
        if (!string.IsNullOrWhiteSpace(avatarKey) && string.Equals(avatarKey, "Stranger", StringComparison.OrdinalIgnoreCase))
        {
            return new DialogueAvatarStyle(
                idleSpriteSheetTexturePath: DialogueAssetPaths.SiayStrangerIdle,
                speakingSpriteSheetTexturePath: DialogueAssetPaths.SiayStrangerSpeaking,
                outerFrameTexturePath: UseAvatarOuterFrame ? DialogueAssetPaths.AvatarOuterFrameComponents1 : null,
                frameWidth: 128,
                frameHeight: 128,
                idleFrameTime: 8,
                speakingFrameTime: 7,
                groupOffsetPixels: AvatarGroupOffsetPixels + new Vector2(-4f, 2f),
                outerFrameOffsetPixels: OuterFrameOffsetPixels,
                avatarScale: 1f,
                avatarOffsetPixels: null);
        }

        if (string.IsNullOrWhiteSpace(avatarKey) || string.Equals(avatarKey, "Default", StringComparison.OrdinalIgnoreCase))
        {
            // 女主默认头像：改用冉妮娅的全身立绘（RaniaCharacterImage1.png，单帧静态）
            return new DialogueAvatarStyle(
                idleSpriteSheetTexturePath: DialogueAssetPaths.RaniyaFullBody,
                speakingSpriteSheetTexturePath: null,
                outerFrameTexturePath: UseAvatarOuterFrame ? DialogueAssetPaths.AvatarOuterFrameComponents1 : null,
                frameWidth: FullBodyAvatarFrameWidth,
                frameHeight: FullBodyAvatarFrameHeight,
                idleFrameTime: 8,
                speakingFrameTime: 7,
                groupOffsetPixels: AvatarGroupOffsetPixels + new Vector2(-4f, 2f),
                outerFrameOffsetPixels: OuterFrameOffsetPixels,
                avatarScale: FullBodyAvatarScale,
                avatarOffsetPixels: FullBodyAvatarExtraOffsetPixels);
        }

        return null;
    }
}
