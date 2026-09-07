#nullable enable
using System;
using Luxcinder.Functions.Features.Dialogue.UI.Avatars;
using Microsoft.Xna.Framework;
using Terraria;
using Luxcinder.Functions.Features.Dialogue.UI.Typewriter;

namespace Luxcinder.Functions.Features.Dialogue.UI.Portraits;

/// <summary>
/// “某类对话”的肖像配置（头像解析 + 抬头区布局/行为）。
/// 由内容侧（Content）注册，UI 侧（Functions）只做通用消费。
/// </summary>
public sealed class DialoguePortraitProfile
{
    public string Id { get; }
    public int Priority { get; }

    public Func<NPC?, string?, bool> MatchesDialogue { get; }

    public string DefaultAvatarPath { get; }

    /// <summary>
    /// 表情根目录（用于把脚本里的 avatar Key 映射到资源路径）。
    /// 例如：Luxcinder/Content/NPCs/TownNPCs/Example/Expression
    /// </summary>
    public string? ExpressionRoot { get; }

    /// <summary>
    /// 自定义头像样式解析器：给脚本里的 avatar Key 映射到“分层/动效头像”的显示方案。
    /// 返回 null 表示使用旧版的单贴图/序列帧头像管线。
    /// </summary>
    public Func<string?, DialogueAvatarStyle?>? AvatarStyleResolver { get; }

    public DialogueHeaderStyle HeaderStyle { get; }

    public DialogueTypewriterKind TypewriterKind { get; }

    public string? TypewriterSoundSetId { get; }

    public DialogueTypewriterSettings TypewriterSettings { get; }

    public DialogueLayoutStyle LayoutStyle { get; }

    public string? DialoguePanelTexturePath { get; }

    public bool UseCenterStretchPanel { get; }

    /// <summary>
    /// 旧版（单贴图/序列帧）头像管线的缩放（允许非等比缩放）。
    /// </summary>
    public Vector2 LegacyAvatarScale2D { get; }

    /// <summary>
    /// 旧版（单贴图/序列帧）头像管线的像素偏移（用于手动对齐）。
    /// </summary>
    public Vector2 LegacyAvatarOffsetPixels { get; }

    public DialoguePortraitProfile(
        string id,
        Func<NPC?, string?, bool> matchesDialogue,
        string defaultAvatarPath,
        string? expressionRoot,
        DialogueHeaderStyle headerStyle,
        Func<string?, DialogueAvatarStyle?>? avatarStyleResolver = null,
        Vector2? legacyAvatarScale2D = null,
        Vector2? legacyAvatarOffsetPixels = null,
        DialogueTypewriterKind typewriterKind = DialogueTypewriterKind.StoryNpc,
        string? typewriterSoundSetId = null,
        DialogueTypewriterSettings? typewriterSettings = null,
        DialogueLayoutStyle? layoutStyle = null,
        string? dialoguePanelTexturePath = null,
        bool useCenterStretchPanel = false,
        int priority = 0)
    {
        Id = id ?? throw new ArgumentNullException(nameof(id));
        MatchesDialogue = matchesDialogue ?? throw new ArgumentNullException(nameof(matchesDialogue));
        DefaultAvatarPath = defaultAvatarPath ?? throw new ArgumentNullException(nameof(defaultAvatarPath));
        ExpressionRoot = expressionRoot;
        HeaderStyle = headerStyle;
        AvatarStyleResolver = avatarStyleResolver;
        LegacyAvatarScale2D = legacyAvatarScale2D ?? Vector2.One;
        LegacyAvatarOffsetPixels = legacyAvatarOffsetPixels ?? Vector2.Zero;
        TypewriterKind = typewriterKind;
        TypewriterSoundSetId = typewriterSoundSetId;
        TypewriterSettings = typewriterSettings ?? DialogueTypewriterSettings.Default;
        LayoutStyle = layoutStyle ?? DialogueLayoutStyle.Default;
        DialoguePanelTexturePath = dialoguePanelTexturePath;
        UseCenterStretchPanel = useCenterStretchPanel;
        Priority = priority;
    }
}
