using System;

namespace Luxcinder.Content.NPCs.Bosses.GoddessDimLight.LinkedEntities;

/// <summary>Latched at the beginning of a combo; health changes never shorten an existing warning.</summary>
internal readonly struct FrostWormAttackProfile
{
    public byte Tier { get; }
    public int Passes => Tier + 2;
    public float CruiseSpeed => 20f + Tier * 3f;
    public float RepositionSpeed => 27f + Tier * 2f;
    public float ChargeSpeed => 36f + Tier * 5f;
    public int WindupTicks => 36 - Tier * 4;
    public int LockTicks => 12;
    public int TurnTicks => 68 - Tier * 4;
    public int RecoveryTicks => 86 - Tier * 4;
    public int LeapTicks => 104 - Tier * 6;
    public int BurrowTicks => 110 - Tier * 14;
    public float FlankDistance => 640f - Tier * 25f;
    public const int ChargeRampTicks = 5;

    public FrostWormAttackProfile(byte tier) => Tier = (byte)Math.Min(2, (int)tier);

    public static FrostWormAttackProfile FromHealth(int life, int maximumLife)
    {
        float ratio = life / (float)Math.Max(1, maximumLife);
        return new FrostWormAttackProfile((byte)(ratio <= 0.33f ? 2 : ratio <= 0.66f ? 1 : 0));
    }

    public float ChargeDistance(float ticks)
    {
        float t = Math.Max(0f, ticks);
        float ramp = Math.Min(t, ChargeRampTicks);
        float u = ramp / ChargeRampTicks;
        // Exact integral of a smoothstep speed ramp from 12 px/tick to the tier's charge speed.
        float rampDistance = 12f * ramp + (ChargeSpeed - 12f) * ChargeRampTicks * (u * u * u - 0.5f * u * u * u * u);
        return rampDistance + Math.Max(0f, t - ChargeRampTicks) * ChargeSpeed;
    }

    public float CompletePassLength(float requestedLength)
    {
        float rampDistance = ChargeDistance(ChargeRampTicks);
        float ticks = ChargeRampTicks + Math.Max(0f, requestedLength - rampDistance) / ChargeSpeed;
        return ChargeDistance(MathF.Ceiling(ticks));
    }
}
