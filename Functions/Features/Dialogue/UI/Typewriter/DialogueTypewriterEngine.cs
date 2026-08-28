#nullable enable

using System;
using Terraria;
using Terraria.Audio;

namespace Luxcinder.Functions.Features.Dialogue.UI.Typewriter;

/// <summary>
/// 对话打字音效引擎。UI 只负责告诉它本次新增了哪些字符，具体音效由发声类型决定。
/// </summary>
public static class DialogueTypewriterEngine
{
    private const float SoundInterval = 0.04f;
    private const int MaxInstances = 32;

    private static readonly SoundStyle[] BossSounds =
    [
        CreateSound("Luxcinder/Assets/Sounds/Boss/NightmaresNucleus/1"),
        CreateSound("Luxcinder/Assets/Sounds/Boss/NightmaresNucleus/2"),
        CreateSound("Luxcinder/Assets/Sounds/Boss/NightmaresNucleus/3"),
    ];

    private static readonly SoundStyle[] ProtagonistSounds =
    [
        CreateSound("Luxcinder/Assets/Sounds/NPC/Siay/SiayTalk"),
        CreateSound("Luxcinder/Assets/Sounds/NPC/Siay/SiayTalk2"),
    ];

    // 剧情 NPC 音效尚未制作，保留独立策略位，避免以后再改 UI。
    private static readonly SoundStyle[] StoryNpcSounds = Array.Empty<SoundStyle>();

    public static float Interval => SoundInterval;

    public static void Play(
        DialogueTypewriterKind kind,
        string text,
        int startIndex,
        int addedCount,
        ref float cooldown)
    {
        if (cooldown > 0f || addedCount <= 0 || string.IsNullOrEmpty(text))
            return;

        SoundStyle[] sounds = GetSounds(kind);
        if (sounds.Length == 0)
            return;

        int end = Math.Min(text.Length, startIndex + addedCount);
        for (int i = Math.Max(0, startIndex); i < end; i++)
        {
            if (char.IsWhiteSpace(text[i]))
                continue;

            SoundEngine.PlaySound(sounds[Main.rand.Next(sounds.Length)] with
            {
                Volume = 0.45f,
                Pitch = Main.rand.NextFloat(-0.05f, 0.05f),
            });
            cooldown = SoundInterval;
            return;
        }
    }

    private static SoundStyle[] GetSounds(DialogueTypewriterKind kind) => kind switch
    {
        DialogueTypewriterKind.Boss => BossSounds,
        DialogueTypewriterKind.Protagonist => ProtagonistSounds,
        _ => StoryNpcSounds,
    };

    private static SoundStyle CreateSound(string path) => new(path)
    {
        MaxInstances = MaxInstances,
        SoundLimitBehavior = SoundLimitBehavior.IgnoreNew,
    };
}
