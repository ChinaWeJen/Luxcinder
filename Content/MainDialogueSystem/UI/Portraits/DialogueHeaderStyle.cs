#nullable enable
using Microsoft.Xna.Framework;

namespace Luxcinder.Content.MainDialogueSystem.UI.Portraits;

/// <summary>
/// 对话“头像/抬头区”的布局与行为配置。
/// 这是 UI 层的通用概念，不绑定任何具体 NPC。
/// </summary>
public readonly struct DialogueHeaderStyle
{
    public readonly float HeaderOffsetY;

    public readonly float NameplateOffsetX;
    public readonly float NameplateGroupOffsetYPercentOfAvatar;
    public readonly float NameplateGroupOffsetYPixels;

    public readonly string? NameplateDecorationTexturePath;
    public readonly float NameplateDecorationScale;
    public readonly Color NameplateTextColor;

    public readonly float DecorationOffsetFromAvatarRightX;
    public readonly float NameTextOffsetFromDecorationX;
    public readonly float NameTextOffsetFromDecorationCenterY;

    public readonly float ContentInsetX;
    public readonly float DialogueExtraTop;
    public readonly float OptionsExtraTop;

    public readonly bool EnableOptionPromptSound;

    public bool HasNameplateDecoration => !string.IsNullOrWhiteSpace(NameplateDecorationTexturePath);

    public DialogueHeaderStyle(
        float headerOffsetY = 0f,
        float nameplateOffsetX = 0f,
        float nameplateGroupOffsetYPercentOfAvatar = 0f,
        float nameplateGroupOffsetYPixels = 0f,
        string? nameplateDecorationTexturePath = null,
        float nameplateDecorationScale = 1f,
        Color? nameplateTextColor = null,
        float decorationOffsetFromAvatarRightX = 0f,
        float nameTextOffsetFromDecorationX = 0f,
        float nameTextOffsetFromDecorationCenterY = 0f,
        float contentInsetX = 0f,
        float dialogueExtraTop = 0f,
        float optionsExtraTop = 0f,
        bool enableOptionPromptSound = false)
    {
        HeaderOffsetY = headerOffsetY;
        NameplateOffsetX = nameplateOffsetX;
        NameplateGroupOffsetYPercentOfAvatar = nameplateGroupOffsetYPercentOfAvatar;
        NameplateGroupOffsetYPixels = nameplateGroupOffsetYPixels;
        NameplateDecorationTexturePath = nameplateDecorationTexturePath;
        NameplateDecorationScale = Math.Max(0.01f, nameplateDecorationScale);
        NameplateTextColor = nameplateTextColor ?? Color.Gold;
        DecorationOffsetFromAvatarRightX = decorationOffsetFromAvatarRightX;
        NameTextOffsetFromDecorationX = nameTextOffsetFromDecorationX;
        NameTextOffsetFromDecorationCenterY = nameTextOffsetFromDecorationCenterY;
        ContentInsetX = contentInsetX;
        DialogueExtraTop = dialogueExtraTop;
        OptionsExtraTop = optionsExtraTop;
        EnableOptionPromptSound = enableOptionPromptSound;
    }
}
