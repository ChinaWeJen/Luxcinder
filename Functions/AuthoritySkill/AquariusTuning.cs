using System.IO;
using System.Text.Json;

namespace Luxcinder.Functions.AuthoritySkill;

public sealed class AquariusTuning
{
    public sealed record Field(string Key, string Label, float Min, float Max, float Step, bool Cosmetic = false);
    public static readonly Field[] Fields = {
        new(nameof(LaserVolume), "激光音量", 0, 1, .05f, true), new(nameof(ShockwaveVolume), "冲击波音量", 0, 1, .05f, true),
        new(nameof(PreviewGain), "预演亮度", 0, 1, .05f, true), new(nameof(BeamBrightness), "激光亮度", 0, 3, .1f, true),
        new(nameof(WaveBrightness), "冲击波亮度", 0, 3, .1f, true), new(nameof(CameraBlendSpeed), "镜头跟随", .001f, 1, .01f, true),
        new(nameof(GrabRadius), "光球抓取半径", 8, 120, 2), new(nameof(BossHoverOffsetY), "主体悬浮高度", -1000, 1000, 10),
        new(nameof(PillarFollowStrength), "石柱跟随力度", .001f, 1, .01f), new(nameof(PillarFollowSmoothing), "石柱平滑", .001f, 1, .01f),
        new(nameof(DialogueBarWidth), "对话条宽度", 160, 1600, 10, true), new(nameof(DialogueBarHeight), "对话条高度", 36, 600, 2, true),
        new(nameof(DialogueBarOffsetY), "对话条偏移", 0, 600, 5, true),
        new(nameof(AttackRestTicks), "攻击间隔（帧）", 1, 300, 5), new(nameof(FenceWarningTicks), "围栏预警（帧）", 48, 120, 3),
        new(nameof(FenceRounds), "围栏轮数", 1, 6, 1), new(nameof(LockWarningTicks), "锁定预警（帧）", 48, 120, 3),
        new(nameof(LockShotInterval), "锁定射击间隔（帧）", 66, 300, 2), new(nameof(LockRaySpeed), "锁定光束速度", 20, 320, 10),
        new(nameof(EffectScale), "预览特效大小", .1f, 3, .1f, true), new(nameof(EffectIntensity), "预览特效强度", 0, 2, .1f, true),
        new(nameof(EffectIntervalTicks), "粒子重播间隔（帧）", 15, 600, 15, true),
        new(nameof(EffectHue), "预览色相", 0, 1, .02f, true), new(nameof(EffectDurationTicks), "特效时长（帧）", 15, 600, 15, true)
    };
    public float AttackRestTicks { get; set; } = 45;
    public float FenceWarningTicks { get; set; } = 48;
    public float FenceRounds { get; set; } = 2;
    public float LockWarningTicks { get; set; } = 48;
    public float LockShotInterval { get; set; } = 72;
    public float LockRaySpeed { get; set; } = 160;
    public float EffectScale { get; set; } = 1;
    public float EffectIntensity { get; set; } = 1;
    public float EffectIntervalTicks { get; set; } = 120;
    public float EffectHue { get; set; } = .58f;
    public float EffectDurationTicks { get; set; } = 90;
    public float LaserVolume { get; set; } = 0.60f;
    public float ShockwaveVolume { get; set; } = 1f;
    public float PreviewGain { get; set; } = 0.5f;
    public float BeamBrightness { get; set; } = 1f;
    public float WaveBrightness { get; set; } = 1f;
    public float CameraBlendSpeed { get; set; } = 0.08f;
    public float GrabRadius { get; set; } = 42f;
    public float BossHoverOffsetY { get; set; } = -170f;
    public float PillarFollowStrength { get; set; } = 0.16f;
    public float PillarFollowSmoothing { get; set; } = 0.18f;
    public float DialogueBarWidth { get; set; } = 300f;
    public float DialogueBarHeight { get; set; } = 48f;
    public float DialogueBarOffsetY { get; set; } = 44f;

    public static AquariusTuning Current { get; internal set; } = new();
    internal static AquariusTuning Attack { get; set; } = new();

    public static AquariusTuning Parse(string json)
    {
        var result = JsonSerializer.Deserialize<AquariusTuning>(json.TrimStart('\uFEFF'), new JsonSerializerOptions
        { PropertyNameCaseInsensitive = true, AllowTrailingCommas = true, ReadCommentHandling = JsonCommentHandling.Skip,
            UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow })
            ?? throw new InvalidDataException("Live tuning cannot be null.");
        foreach (var field in Fields)
            Check((float)typeof(AquariusTuning).GetProperty(field.Key).GetValue(result), field.Min, field.Max, field.Key);
        if (result.LockShotInterval < result.LockWarningTicks + 18)
            throw new InvalidDataException("LockShotInterval must leave at least 18 ticks after LockWarningTicks.");
        return result;
    }

    public void PreserveGameplayFrom(AquariusTuning previous)
    {
        foreach (var field in Fields)
            if (!field.Cosmetic) { var property = typeof(AquariusTuning).GetProperty(field.Key); property.SetValue(this, property.GetValue(previous)); }
    }

    private static void Check(float value, float min, float max, string name)
    {
        if (!float.IsFinite(value) || value < min || value > max)
            throw new InvalidDataException($"{name} must be between {min} and {max}.");
    }
}
