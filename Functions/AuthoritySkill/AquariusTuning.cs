using System.IO;
using System.Text.Json;

namespace Luxcinder.Functions.AuthoritySkill;

public sealed class AquariusTuning
{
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

    public static AquariusTuning Parse(string json)
    {
        var result = JsonSerializer.Deserialize<AquariusTuning>(json.TrimStart('\uFEFF'), new JsonSerializerOptions
        { PropertyNameCaseInsensitive = true, AllowTrailingCommas = true, ReadCommentHandling = JsonCommentHandling.Skip,
            UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow })
            ?? throw new InvalidDataException("Live tuning cannot be null.");
        Check(result.LaserVolume, 0, 1, nameof(LaserVolume));
        Check(result.ShockwaveVolume, 0, 1, nameof(ShockwaveVolume));
        Check(result.PreviewGain, 0, 1, nameof(PreviewGain));
        Check(result.BeamBrightness, 0, 3, nameof(BeamBrightness));
        Check(result.WaveBrightness, 0, 3, nameof(WaveBrightness));
        Check(result.CameraBlendSpeed, 0.001f, 1, nameof(CameraBlendSpeed));
        Check(result.GrabRadius, 8, 120, nameof(GrabRadius));
        Check(result.BossHoverOffsetY, -1000, 1000, nameof(BossHoverOffsetY));
        Check(result.PillarFollowStrength, 0.001f, 1, nameof(PillarFollowStrength));
        Check(result.PillarFollowSmoothing, 0.001f, 1, nameof(PillarFollowSmoothing));
        Check(result.DialogueBarWidth, 160, 1600, nameof(DialogueBarWidth));
        Check(result.DialogueBarHeight, 36, 600, nameof(DialogueBarHeight));
        Check(result.DialogueBarOffsetY, 0, 600, nameof(DialogueBarOffsetY));
        return result;
    }

    private static void Check(float value, float min, float max, string name)
    {
        if (!float.IsFinite(value) || value < min || value > max)
            throw new InvalidDataException($"{name} must be between {min} and {max}.");
    }
}
